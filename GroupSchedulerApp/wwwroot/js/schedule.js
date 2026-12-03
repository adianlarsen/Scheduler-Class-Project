// Schedule management and Canvas course integration.

import {
    applyCurrentProfile,
    get,
    post,
    element,
    showMessage,
    getUserId,
    fillInput,
    readId,
    handleForm,
    validateTimeRange
} from "./api.js";

import {
    initializeCanvasAuth,
    getCanvasStatus
} from "./canvasAuth.js";

// Automatically populate the selected scheduler user.
applyCurrentProfile(["scheduleUserId"]);

// =========================================
// CANVAS COURSE RETRIEVAL
// =========================================

// Retrieve courses belonging to the connected Canvas account.
async function loadCanvasCourses() {
    const button = element("loadCanvasCourses");
    const container = element("canvasCourseList");

    button.disabled = true;
    button.textContent = "Loading...";

    try {
        // Verify that Canvas is connected.
        const status = await getCanvasStatus();

        if (!status.connected) {
            container.textContent = "Connect your Canvas account first.";

            await initializeCanvasAuth();

            return;
        }

        // Request courses from the ASP.NET backend.
        const courses = await get("/canvas/courses");

        container.replaceChildren();

        if (!courses.length) {
            container.textContent = "No Canvas courses found.";
            return;
        }

        // Display each returned course.
        for (const course of courses) {
            const item = document.createElement("div");

            item.className = "course-item";

            const name = document.createElement("h3");

            name.textContent = course.name;

            const code = document.createElement("p");

            code.textContent =
                course.courseCode || "No course code";

            const id = document.createElement("p");

            id.textContent =
                `Canvas ID: ${course.canvasCourseId}`;

            const useCourse = document.createElement("button");

            useCourse.type = "button";
            useCourse.className = "btn btn-secondary btn-small";
            useCourse.textContent = "Use Class Name";

            // Transfer the Canvas course name into a class entry.
            useCourse.addEventListener("click", () => {
                let input = Array.from(
                    document.querySelectorAll(
                        '[name="className"]'
                    )
                ).find(field => !field.value.trim());

                // Create a new class entry when necessary.
                if (!input) {
                    const entry = addClassEntry();

                    input = entry.querySelector(
                        '[name="className"]'
                    );
                }

                input.value = course.name;

                input.focus();

                showMessage(
                    "Enter the meeting days and times for this class."
                );
            });

            item.append(name, code, id, useCourse);

            container.appendChild(item);
        }

        showMessage(
            `${courses.length} Canvas courses loaded successfully.`
        );
    } catch (error) {
        container.replaceChildren();

        showMessage(error.message, "error");
    } finally {
        button.textContent = "Load Canvas Courses";

        // Recheck whether the connection is still active.
        try {
            const status = await getCanvasStatus();

            button.disabled = !status.connected;

            if (!status.connected) {
                await initializeCanvasAuth();
            }
        } catch {
            button.disabled = true;
        }
    }
}

// Connect the Canvas course button.
element("loadCanvasCourses").addEventListener(
    "click",
    loadCanvasCourses
);

// =========================================
// CALENDAR FILE IMPORT
// =========================================

// Hold the current calendar preview until confirmed.
let pendingCalendar = null;
let previewVersion = 0;

// Clear an existing preview.
function clearCalendarPreview() {
    previewVersion++;

    pendingCalendar = null;

    element("calendarPreview").hidden = true;
    element("previewEvents").replaceChildren();
    element("previewSummary").textContent = "";
}

// Clear the preview if a different calendar is selected.
element("calendarFile").addEventListener(
    "change",
    clearCalendarPreview
);

element("scheduleUserId").addEventListener(
    "input",
    clearCalendarPreview
);

// Preview a calendar before saving it.
handleForm("importScheduleForm", async () => {
    clearCalendarPreview();

    const version = previewVersion;

    const userId = readId("scheduleUserId");

    const file = element("calendarFile").files[0];

    if (!file) {
        throw new Error("Select a calendar file.");
    }

    if (!file.name.toLowerCase().endsWith(".ics")) {
        throw new Error("Select an .ics calendar file.");
    }

    if (file.size > 5000000) {
        throw new Error("Calendar files must be 5 MB or smaller.");
    }

    const content = await file.text();

    if (!content.trim()) {
        throw new Error("The selected calendar is empty.");
    }

    if (!content.toUpperCase().includes("BEGIN:VCALENDAR")) {
        throw new Error("This file is not a valid iCalendar file.");
    }

    const result = await post("/schedules/import/preview", {
        userId: userId,
        busyBlocks: null,
        icsContent: content
    });

    if (version !== previewVersion) {
        return;
    }

    pendingCalendar = {
        userId: userId,
        content: content
    };

    element("calendarPreview").hidden = false;

    element("previewSummary").textContent =
        `${result.total} events detected. ` +
        `${result.newEvents} new events and ` +
        `${result.duplicates} duplicates.`;

    const container = element("previewEvents");

    container.replaceChildren();

    // Display imported event information.
    for (const event of result.events) {
        const row = document.createElement("div");

        row.className = "preview-event";

        const title = document.createElement("strong");

        title.textContent = event.title;

        const date = document.createElement("p");

        date.textContent =
            `${new Date(event.start).toLocaleString()} – ` +
            `${new Date(event.end).toLocaleString()}`;

        const status = document.createElement("span");

        status.className = event.duplicate
            ? "preview-duplicate"
            : "preview-new";

        status.textContent = event.duplicate
            ? "Already scheduled"
            : "New event";

        row.append(title, date, status);

        container.appendChild(row);
    }

    element("confirmCalendarImport").disabled =
        result.newEvents === 0;

    element("calendarPreview").scrollIntoView({
        behavior: "smooth",
        block: "center"
    });

    if (result.newEvents === 0) {
        showMessage(
            "All detected events are already scheduled.",
            "info"
        );
    } else {
        showMessage(
            "Review the calendar events before confirming.",
            "info"
        );
    }
});

// Confirm and save the imported events.
element("confirmCalendarImport").addEventListener(
    "click",
    async () => {
        if (!pendingCalendar) {
            return;
        }

        const button = element("confirmCalendarImport");

        const preview = pendingCalendar;

        button.disabled = true;
        button.textContent = "Importing...";

        element("calendarFile").disabled = true;
        element("cancelCalendarImport").disabled = true;

        try {
            if (readId("scheduleUserId") !== preview.userId) {
                throw new Error(
                    "The selected profile changed. Preview again."
                );
            }

            const result = await post(
                "/schedules/import/merge",
                {
                    userId: preview.userId,
                    busyBlocks: null,
                    icsContent: preview.content
                }
            );

            clearCalendarPreview();

            element("importScheduleForm").reset();

            showMessage(
                `Imported ${result.added} events. ` +
                `Skipped ${result.skipped} duplicates. ` +
                `${result.total} total commitments saved.`
            );
        } catch (error) {
            showMessage(error.message, "error");
        } finally {
            button.disabled = false;
            button.textContent = "Confirm Import";

            element("calendarFile").disabled = false;
            element("cancelCalendarImport").disabled = false;
        }
    }
);

// Cancel an import without modifying the schedule.
element("cancelCalendarImport").addEventListener(
    "click",
    () => {
        clearCalendarPreview();

        element("importScheduleForm").reset();

        showMessage(
            "Calendar import canceled. Your schedule was unchanged.",
            "info"
        );
    }
);

// =========================================
// DYNAMIC FORM ENTRIES
// =========================================

// Duplicate a class or busy time entry.
function duplicateEntry(containerId, selector, buttonText) {
    const container = element(containerId);

    const original = container.querySelector(selector);

    const copy = original.cloneNode(true);

    // Clear values copied from the original entry.
    for (const input of copy.querySelectorAll("input")) {
        if (input.type === "checkbox") {
            input.checked = false;
        } else {
            input.value = "";
        }
    }

    // Add a button to remove this entry.
    const removeButton = document.createElement("button");

    removeButton.type = "button";
    removeButton.className = "btn btn-danger btn-small";
    removeButton.textContent = buttonText;

    removeButton.addEventListener("click", () => {
        copy.remove();
    });

    copy.appendChild(removeButton);

    container.appendChild(copy);

    return copy;
}

// Remove additional entries after a successful submission.
function resetEntries(selector) {
    document.querySelectorAll(selector)
        .forEach((entry, index) => {
            if (index > 0) {
                entry.remove();
            }
        });
}

// =========================================
// RECURRING CLASS SCHEDULES
// =========================================

// Add another recurring class.
function addClassEntry() {
    return duplicateEntry(
        "classEntries",
        ".class-entry",
        "Remove Class"
    );
}

// Connect the add class button.
element("addClass").addEventListener("click", () => {
    addClassEntry();
});

// Submit recurring class information.
handleForm("classTimesForm", async form => {
    const userId = readId("scheduleUserId");

    const semesterStart = element("semesterStart").value;
    const semesterEnd = element("semesterEnd").value;

    // Validate semester dates.
    if (!semesterStart || !semesterEnd) {
        throw new Error("Enter both semester dates.");
    }

    if (semesterEnd < semesterStart) {
        throw new Error(
            "The semester end date cannot precede its start date."
        );
    }

    const classes = [];

    const entries = document.querySelectorAll(".class-entry");

    // Retrieve information from every class entry.
    for (const entry of entries) {
        const name = entry
            .querySelector('[name="className"]')
            .value.trim();

        const startTime = entry
            .querySelector('[name="startTime"]')
            .value;

        const endTime = entry
            .querySelector('[name="endTime"]')
            .value;

        const days = Array.from(
            entry.querySelectorAll('[name="days"]:checked')
        ).map(day => day.value);

        // Validate each class.
        if (!name) {
            throw new Error(
                "Enter a name for every class."
            );
        }

        if (days.length === 0) {
            throw new Error(
                `Select meeting days for ${name}.`
            );
        }

        if (!startTime || !endTime || endTime <= startTime) {
            throw new Error(
                `Check the time range for ${name}.`
            );
        }

        // Construct the class request object.
        classes.push({
            name: name,
            days: days,
            startTime: startTime,
            endTime: endTime
        });
    }

    // Submit the class schedule to the backend.
    const result = await post("/schedules/class-times", {
        userId: userId,
        semesterStart: semesterStart,
        semesterEnd: semesterEnd,
        classes: classes
    });

    form.reset();

    resetEntries(".class-entry");

    showMessage(
        `${result.blocksAdded} class meetings added. ` +
        `${result.totalBlocks} total busy blocks saved.`
    );
});

// =========================================
// MANUAL BUSY TIMES
// =========================================

// Save a single commitment without replacing the schedule.
handleForm("busyBlockForm", async form => {
    const userId = readId("scheduleUserId");

    const title = element("busyTitle").value.trim();
    const start = element("busyStart").value;
    const end = element("busyEnd").value;

    if (!title) {
        throw new Error("Enter a commitment name.");
    }

    validateTimeRange(start, end);

    await post(`/schedules/user/${userId}/blocks`, {
        title: title,
        start: start,
        end: end
    });

    form.reset();

    showMessage(`"${title}" added to your calendar.`);
});

// =========================================
// PAGE INITIALIZATION
// =========================================

// Initialize Canvas authorization when the page loads.
async function initializeSchedule() {
    const parameters = new URLSearchParams(
        window.location.search
    );

    const justConnected =
        parameters.get("canvas") === "connected";

    await initializeCanvasAuth();

    // Automatically retrieve courses after a successful OAuth login.
    if (justConnected && !element("loadCanvasCourses").disabled) {
        await loadCanvasCourses();
    }
}

initializeSchedule();
