// Group availability and meeting scheduling.

import {
    setupGroupSelectors,
    get,
    post,
    element,
    showMessage,
    getGroupId,
    setGroupId,
    fillInput,
    readId,
    handleForm,
    formatDate,
    toDateTimeInput,
    validateTimeRange
} from "./api.js";

fillInput("availabilityGroupId", getGroupId());
fillInput("meetingGroupId", getGroupId());

// Divide available time into fixed-length meeting slots.
function* generateMeetingSlots(blocks, minutes) {
    const duration = minutes * 60000;

    for (const block of blocks) {
        let start = Math.ceil(
            new Date(block.start).getTime() / 60000
        ) * 60000;

        const end = new Date(block.end).getTime();

        // Only return complete meeting slots.
        while (start + duration <= end) {
            yield {
                start: new Date(start),
                end: new Date(start + duration)
            };

            start += duration;
        }
    }
}

// Display individual meeting options.
function displayAvailability(result, minutes) {
    const container = element("availabilityResults");

    container.replaceChildren();

    const blocks = result.freeBlocks ?? [];

    const slots = generateMeetingSlots(blocks, minutes);

    let next = slots.next();

    if (next.done) {
        const message = document.createElement("p");

        message.className = "empty-state";

        message.textContent =
            `No available ${minutes}-minute meetings found.`;

        container.appendChild(message);

        return;
    }

    // Display a maximum of 12 options at a time.
    function showMore() {
        const previousButton = element("showMoreMeetings");

        if (previousButton) {
            previousButton.remove();
        }

        let displayed = 0;

        while (!next.done && displayed < 12) {
            const slot = next.value;

            const template = element("availabilityTemplate");

            const item = template.content.cloneNode(true);

            const date = slot.start.toLocaleDateString(
                "en-US",
                {
                    weekday: "long",
                    month: "long",
                    day: "numeric",
                    year: "numeric"
                }
            );

            const timeOptions = {
                hour: "numeric",
                minute: "2-digit"
            };

            const startTime = slot.start.toLocaleTimeString(
                "en-US",
                timeOptions
            );

            const endTime = slot.end.toLocaleTimeString(
                "en-US",
                timeOptions
            );

            item.querySelector(".available-date").textContent =
                date;

            const sameDay =
                slot.start.toDateString() === slot.end.toDateString();

            const endLabel = sameDay
                ? endTime
                : `${slot.end.toLocaleDateString()} ${endTime}`;

            item.querySelector(".available-time").textContent =
                `${startTime} – ${endLabel} (${minutes} minutes)`;

            const button = item.querySelector(".select-time");

            button.addEventListener("click", () => {
                element("meetingGroupId").value =
                    result.groupId;

                element("meetingStart").value =
                    toDateTimeInput(slot.start);

                element("meetingEnd").value =
                    toDateTimeInput(slot.end);

                element("meetingForm").scrollIntoView({
                    behavior: "smooth",
                    block: "center"
                });

                element("meetingTitle").focus();

                showMessage(
                    `${minutes}-minute meeting selected.`
                );
            });

            container.appendChild(item);

            displayed++;

            next = slots.next();
        }

        // Allow the user to retrieve additional results.
        if (!next.done) {
            const moreButton = document.createElement("button");

            moreButton.type = "button";
            moreButton.id = "showMoreMeetings";
            moreButton.className = "btn btn-secondary";

            moreButton.textContent = "Show More Times";

            moreButton.addEventListener("click", showMore);

            container.appendChild(moreButton);
        }
    }

    showMore();
}

// Calculate the meeting end time automatically.
function updateMeetingEnd() {
    const start = element("meetingStart").value;

    const minutes = Number(element("minMinutes").value);

    if (!start || !Number.isInteger(minutes) || minutes < 1) {
        element("meetingEnd").value = "";
        return;
    }

    const end = new Date(
        new Date(start).getTime() + minutes * 60000
    );

    if (Number.isNaN(end.getTime())) {
        element("meetingEnd").value = "";
        return;
    }

    element("meetingEnd").value = toDateTimeInput(end);
}

// End time is determined by the requested meeting length.
element("meetingEnd").readOnly = true;

element("meetingStart").addEventListener(
    "input",
    updateMeetingEnd
);

// Clear outdated suggestions when the duration changes.
element("minMinutes").addEventListener("input", () => {
    updateMeetingEnd();

    element("availabilityResults").textContent =
        "Search again using the new meeting length.";
});

// Clear previous results when changing search dates.
for (const id of ["availabilityStart", "availabilityEnd"]) {
    element(id).addEventListener("input", () => {
        element("availabilityResults").textContent =
            "Search again using the new date range.";
    });
}

// Search for common availability.
handleForm("availabilityForm", async () => {
    const groupId = readId("availabilityGroupId");

    const start = element("availabilityStart").value;
    const end = element("availabilityEnd").value;

    const minMinutes = Number(element("minMinutes").value);

    validateTimeRange(start, end);

    if (!Number.isInteger(minMinutes) || minMinutes < 1) {
        throw new Error("Enter a valid meeting duration.");
    }

    element("availabilityResults").replaceChildren();

    // Construct the query string expected by the controller.
    const parameters = new URLSearchParams({
        start: start,
        end: end,
        minMinutes: String(minMinutes)
    });

    const [result, group] = await Promise.all([
        get(`/schedules/group/${groupId}/availability?${parameters}`),
        get(`/groups/${groupId}`)
    ]);

    setGroupId(groupId);

    element("meetingGroupId").value = groupId;

    displayAvailability(result, minMinutes);

    const memberCount = group.members?.filter(Boolean).length ?? 0;

    if (result.schedulesCounted < memberCount) {
        showMessage(
            `Only ${result.schedulesCounted} of ${memberCount} ` +
            "member schedules were included. Availability may be incomplete.",
            "info"
        );

        return;
    }

    showMessage(
        result.freeBlocks.length
            ? `Showing available ${minMinutes}-minute meetings.`
            : `No ${minMinutes}-minute meetings available.`
    );
});

// Create a meeting.
handleForm("meetingForm", async form => {
    const groupId = readId("meetingGroupId");

    const title = element("meetingTitle").value.trim();

    const minutes = Number(element("minMinutes").value);

    if (!Number.isInteger(minutes) || minutes < 1) {
        throw new Error("Enter a valid meeting length.");
    }

    updateMeetingEnd();

    const start = element("meetingStart").value;
    const end = element("meetingEnd").value;

    if (!title) {
        throw new Error("Enter a meeting title.");
    }

    validateTimeRange(start, end);

    const meeting = await post("/schedules/meetings", {
        groupId: groupId,
        title: title,
        start: start,
        end: end
    });

    setGroupId(groupId);

    // Display the returned meeting information.
    element("createdMeetingId").textContent = meeting.id;
    element("createdMeetingTitle").textContent = meeting.title;

    element("createdMeetingStart").textContent =
        formatDate(meeting.start);

    element("createdMeetingEnd").textContent =
        formatDate(meeting.end);

    element("meetingConfirmation").hidden = false;

    form.reset();

    fillInput("meetingGroupId", groupId);

    element("availabilityResults").textContent =
        "Run another search to refresh availability.";

    showMessage("Meeting scheduled successfully.");
});


// Initialize meeting group dropdowns.
async function initializeMeetings() {
    await setupGroupSelectors([
        "availabilityGroupId",
        "meetingGroupId"
    ]);

    // Keep both group selections synchronized.
    for (const id of [
        "availabilityGroupId",
        "meetingGroupId"
    ]) {
        element(id).addEventListener("change", () => {
            const selected = Number(element(id).value);

            if (!selected) {
                return;
            }

            setGroupId(selected);

            element("availabilityGroupId").value = selected;
            element("meetingGroupId").value = selected;

            element("availabilityResults").textContent =
                "Run a search for the selected group.";

            element("meetingConfirmation").hidden = true;
        });
    }

    // Use a date selected from the calendar.
    const parameters = new URLSearchParams(
        window.location.search
    );

    const date = parameters.get("date");

    if (date && /^\d{4}-\d{2}-\d{2}$/.test(date)) {
        element("availabilityStart").value = date + "T08:00";
        element("availabilityEnd").value = date + "T17:00";

        element("meetingStart").value = date + "T09:00";
        updateMeetingEnd();
    }
}

initializeMeetings();
