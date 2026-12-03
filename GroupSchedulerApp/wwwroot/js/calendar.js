// Interactive calendar and event management.

import {
    applyCurrentProfile,
    put,
    post,
    get,
    remove,
    element,
    showMessage,
    getUserId,
    setGroupId,
    fillInput,
    readId,
    handleForm,
    formatDate,
    toDateTimeInput,
    validateTimeRange
} from "./api.js";

// Current calendar state.
let currentMonth = new Date();
let selectedDate = new Date();

let calendarEvents = [];
let currentUserId = null;
let editingEvent = null;
let requestVersion = 0;

const weekdays = [
    "Sunday",
    "Monday",
    "Tuesday",
    "Wednesday",
    "Thursday",
    "Friday",
    "Saturday"
];

const eventLabels = {
    Busy: "Personal",
    Meeting: "Meeting",
    Task: "Task Deadline",
    WorkSession: "Work Session"
};

// Compare two dates without comparing their times.
function sameDay(first, second) {
    return first.getFullYear() === second.getFullYear() &&
        first.getMonth() === second.getMonth() &&
        first.getDate() === second.getDate();
}

// Get the first visible Sunday of the calendar.
function getCalendarStart() {
    const first = new Date(
        currentMonth.getFullYear(),
        currentMonth.getMonth(),
        1
    );

    first.setDate(first.getDate() - first.getDay());

    return first;
}

// Get the end of the six-week calendar view.
function getCalendarEnd() {
    const end = getCalendarStart();

    end.setDate(end.getDate() + 42);

    return end;
}

// Retrieve events that occur on a particular day.
function getDayEvents(date) {
    const start = new Date(
        date.getFullYear(),
        date.getMonth(),
        date.getDate()
    );

    const end = new Date(start);
    end.setDate(end.getDate() + 1);

    const filter = element("eventFilter").value;

    return calendarEvents.filter(event => {
        if (filter !== "All" && event.eventType !== filter) {
            return false;
        }

        const eventStart = new Date(event.start);
        const eventEnd = new Date(event.end);

        // Task deadlines occur at a single point in time.
        if (event.eventType === "Task") {
            return eventStart >= start && eventStart < end;
        }

        return eventStart < end && eventEnd > start;
    });
}

// Create a calendar event label.
function createEventLabel(event) {
    const label = document.createElement("span");

    label.className =
        `calendar-event event-${event.eventType.toLowerCase()}`;

    label.textContent = event.title;

    label.title =
        `${event.title} - ${formatDate(event.start)}`;

    return label;
}

// Render the monthly calendar.
function renderCalendar() {
    const grid = element("calendarGrid");

    grid.replaceChildren();

    element("calendarTitle").textContent =
        currentMonth.toLocaleDateString("en-US", {
            month: "long",
            year: "numeric"
        });

    // Create weekday headings.
    for (const weekday of weekdays) {
        const heading = document.createElement("div");

        heading.className = "calendar-weekday";
        heading.textContent = weekday.substring(0, 3);

        grid.appendChild(heading);
    }

    const start = getCalendarStart();
    const today = new Date();

    // Render six weeks of dates.
    for (let i = 0; i < 42; i++) {
        const date = new Date(start);

        date.setDate(start.getDate() + i);

        const day = document.createElement("button");

        day.type = "button";
        day.className = "calendar-day";

        if (date.getMonth() !== currentMonth.getMonth()) {
            day.classList.add("outside-month");
        }

        if (sameDay(date, today)) {
            day.classList.add("today");
        }

        if (sameDay(date, selectedDate)) {
            day.classList.add("selected");
        }

        const number = document.createElement("span");

        number.className = "day-number";
        number.textContent = date.getDate();

        day.appendChild(number);

        const events = getDayEvents(date);

        day.setAttribute(
            "aria-label",
            `${date.toDateString()}, ${events.length} events`
        );

        // Display up to three events within the calendar cell.
        for (const event of events.slice(0, 3)) {
            day.appendChild(createEventLabel(event));
        }

        if (events.length > 3) {
            const more = document.createElement("span");

            more.className = "more-events";
            more.textContent = `+${events.length - 3} more`;

            day.appendChild(more);
        }

        // Display detailed information when selecting a date.
        day.addEventListener("click", () => {
            selectedDate = new Date(date);

            renderCalendar();
            renderDayEvents();
        });

        grid.appendChild(day);
    }
}

// Create a paragraph safely.
function createParagraph(text) {
    const paragraph = document.createElement("p");

    paragraph.textContent = text;

    return paragraph;
}

// Retrieve the correct endpoint for an editable event.
function getEventEndpoint(event) {
    if (event.eventType === "Busy") {
        if (!event.blockId) {
            throw new Error("This commitment has no stored ID.");
        }

        return `/schedules/user/${currentUserId}/blocks/${event.blockId}`;
    }

    if (event.eventType === "Meeting") {
        return `/schedules/meetings/${event.id}`;
    }

    if (event.eventType === "WorkSession") {
        return `/work-sessions/${event.id}`;
    }

    throw new Error("This event cannot be edited.");
}

// Open the event editing dialog.
function openEditor(event) {
    editingEvent = event;

    element("editError").textContent = "";

    element("editorHeading").textContent =
        event.isNew ? "Add Commitment" : "Edit Event";

    const isMeeting =
        event.eventType === "Meeting" ||
        event.eventType === "Busy";

    element("titleField").hidden = !isMeeting;
    element("editTitle").required = isMeeting;

    element("editTitle").value = event.title;

    element("editStart").value =
        toDateTimeInput(event.start);

    element("editEnd").value =
        toDateTimeInput(event.end);

    element("eventEditor").showModal();
}

// Delete a meeting or work session.
async function deleteEvent(event) {
    const confirmed = confirm(
        event.eventType === "Busy"
            ? `Delete "${event.title}" from your calendar?`
            : `Delete "${event.title}" for all participants?`
    );

    if (!confirmed) {
        return;
    }

    try {
        const endpoint = getEventEndpoint(event);

        await remove(endpoint);

        showMessage("Event deleted successfully.");

        await loadCalendar();
    } catch (error) {
        showMessage(error.message, "error");
    }
}

// Display all events for the selected day.
function renderDayEvents() {
    const container = element("dayEvents");

    container.replaceChildren();

    element("selectedDate").textContent =
        selectedDate.toLocaleDateString("en-US", {
            weekday: "long",
            month: "long",
            day: "numeric",
            year: "numeric"
        });

    const events = getDayEvents(selectedDate);

    if (events.length === 0) {
        const empty = createParagraph(
            currentUserId
                ? "No events scheduled for this day."
                : "Load a user profile to view events."
        );

        empty.className = "empty-state";

        container.appendChild(empty);

        return;
    }

    for (const event of events) {
        const card = document.createElement("article");

        card.className = "event-details";

        const label = document.createElement("span");

        label.className =
            `event-label event-${event.eventType.toLowerCase()}`;

        label.textContent = eventLabels[event.eventType];

        const title = document.createElement("h3");

        title.textContent = event.title;

        card.append(label, title);

        if (event.eventType === "Task") {
            card.appendChild(
                createParagraph(`Due: ${formatDate(event.start)}`)
            );
        } else {
            card.appendChild(
                createParagraph(`Start: ${formatDate(event.start)}`)
            );

            card.appendChild(
                createParagraph(`End: ${formatDate(event.end)}`)
            );
        }

        if (event.groupName) {
            card.appendChild(
                createParagraph(`Group: ${event.groupName}`)
            );
        }

        if (event.description) {
            card.appendChild(
                createParagraph(event.description)
            );
        }

        if (event.participants?.length) {
            card.appendChild(
                createParagraph(
                    `Participants: ${event.participants.join(", ")}`
                )
            );
        }

        // Meetings and work sessions can be edited or deleted.
        if (event.eventType === "Busy" ||
            event.eventType === "Meeting" ||
            event.eventType === "WorkSession") {

            const buttons = document.createElement("div");

            buttons.className = "button-group";

            const editButton = document.createElement("button");

            editButton.type = "button";
            editButton.className = "btn btn-secondary btn-small";
            editButton.textContent = "Edit";

            editButton.addEventListener("click", () => {
                openEditor(event);
            });

            const deleteButton = document.createElement("button");

            deleteButton.type = "button";
            deleteButton.className = "btn btn-danger btn-small";
            deleteButton.textContent = "Delete";

            deleteButton.addEventListener("click", () => {
                deleteEvent(event);
            });

            buttons.append(editButton, deleteButton);

            card.appendChild(buttons);
        }

        container.appendChild(card);
    }
}

// Display the user's groups.
function displayGroups(groups) {
    const container = element("calendarGroups");

    container.replaceChildren();

    if (!groups.length) {
        container.appendChild(
            createParagraph("You have not joined any groups.")
        );

        return;
    }

    for (const group of groups) {
        const row = document.createElement("div");

        row.className = "calendar-group";

        const information = document.createElement("div");

        const title = document.createElement("h3");

        title.textContent = group.name;

        information.appendChild(title);

        information.appendChild(
            createParagraph(
                `Group ID: ${group.id} | Members: ${group.memberCount}`
            )
        );

        const button = document.createElement("button");

        button.type = "button";
        button.className = "btn btn-secondary";
        button.textContent = "View Group";

        button.addEventListener("click", () => {
            setGroupId(group.id);

            window.location.href = "groups.html";
        });

        row.append(information, button);

        container.appendChild(row);
    }
}

// Retrieve calendar data from the backend.
async function loadCalendar() {
    const version = ++requestVersion;

    if (!currentUserId) {
        calendarEvents = [];

        renderCalendar();
        renderDayEvents();

        return;
    }

    const userId = currentUserId;

    const parameters = new URLSearchParams({
        start: toDateTimeInput(getCalendarStart()),
        end: toDateTimeInput(getCalendarEnd())
    });

    calendarEvents = [];

    element("calendarGroups").replaceChildren();

    renderCalendar();

    element("dayEvents").textContent = "Loading events...";

    try {
        const [events, groups] = await Promise.all([
            get(`/calendar/user/${userId}?${parameters}`),
            get(`/users/${userId}/groups`)
        ]);

        // Ignore results from an older request.
        if (version !== requestVersion) {
            return;
        }

        calendarEvents = events;

        renderCalendar();
        renderDayEvents();
        displayGroups(groups);
    } catch (error) {
        if (version !== requestVersion) {
            return;
        }

        calendarEvents = [];

        renderCalendar();

        element("dayEvents").textContent =
            "Unable to load calendar events.";

        showMessage(error.message, "error");
    }
}

// Handle manual calendar retrieval.
handleForm("calendarForm", async () => {
    currentUserId = readId("calendarUserId");

    await loadCalendar();
});

// Change the displayed month.
async function changeMonth(amount) {
    currentMonth = new Date(
        currentMonth.getFullYear(),
        currentMonth.getMonth() + amount,
        1
    );

    selectedDate = new Date(currentMonth);

    await loadCalendar();
}

// Previous month.
element("previousMonth").addEventListener("click", () => {
    changeMonth(-1);
});

// Next month.
element("nextMonth").addEventListener("click", () => {
    changeMonth(1);
});

// Return to today's date.
element("todayButton").addEventListener("click", async () => {
    currentMonth = new Date();
    selectedDate = new Date();

    await loadCalendar();
});

// Filter displayed event types.
element("eventFilter").addEventListener("change", () => {
    renderCalendar();
    renderDayEvents();
});

// Close the event editor.
element("cancelEdit").addEventListener("click", () => {
    element("eventEditor").close();
});

// Save an edited event.
element("editEventForm").addEventListener("submit", async event => {
    event.preventDefault();

    if (!editingEvent) {
        return;
    }

    const saveButton = event.currentTarget
        .querySelector('button[type="submit"]');

    saveButton.disabled = true;

    try {
        const start = element("editStart").value;
        const end = element("editEnd").value;

        validateTimeRange(start, end);

        const body = {
            start: start,
            end: end
        };

        if (editingEvent.eventType === "Meeting" ||
            editingEvent.eventType === "Busy") {
            body.title = element("editTitle").value.trim();

            if (!body.title) {
                throw new Error("Enter an event title.");
            }
        }

        const creating = editingEvent.isNew === true;

        if (creating) {
            await post(
                `/schedules/user/${currentUserId}/blocks`,
                body
            );
        } else {
            const endpoint = getEventEndpoint(editingEvent);

            await put(endpoint, body);
        }

        element("eventEditor").close();

        editingEvent = null;

        showMessage(
            creating
                ? "Commitment added successfully."
                : "Event updated successfully."
        );

        await loadCalendar();
    } catch (error) {
        element("editError").textContent = error.message;
    } finally {
        saveButton.disabled = false;
    }
});

// Initialize the calendar with the selected scheduler profile.
async function initializeCalendar() {
    currentUserId = getUserId();

    applyCurrentProfile(["calendarUserId"]);

    await loadCalendar();
}

initializeCalendar();


// Add a new personal commitment on the selected day.
element("addCalendarEvent").addEventListener("click", () => {
    if (!currentUserId) {
        showMessage("Load a scheduler profile first.", "error");
        return;
    }

    const start = new Date(selectedDate);

    start.setHours(9, 0, 0, 0);

    const end = new Date(start);

    end.setHours(10, 0, 0, 0);

    openEditor({
        eventType: "Busy",
        title: "",
        start: start,
        end: end,
        isNew: true
    });
});

// Open meeting creation using the selected date.
element("scheduleCalendarMeeting").addEventListener(
    "click",
    () => {
        const date = toDateTimeInput(selectedDate).slice(0, 10);

        window.location.href =
            `meetings.html?date=${encodeURIComponent(date)}`;
    }
);
