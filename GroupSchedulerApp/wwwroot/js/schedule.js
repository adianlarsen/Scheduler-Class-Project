// Schedule management and Canvas course integration.

import {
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
fillInput("scheduleUserId", getUserId());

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

// Read an uploaded ICS calendar file.
handleForm("importScheduleForm", async form => {
    const userId = readId("scheduleUserId");

    const file = element("calendarFile").files[0];

    if (!file) {
        throw new Error("Select a calendar file.");
    }

    if (!file.name.toLowerCase().endsWith(".ics")) {
        throw new Error("Select a valid .ics calendar file.");
    }

    const content = await file.text();

    if (!content.trim()) {
        throw new Error("The calendar file is empty.");
    }

    // Importing replaces existing busy blocks.
    const confirmed = confirm(
        `Replace all existing busy times for user ${userId} ` +
        "with this calendar?"
    );

    if (!confirmed) {
        return;
    }

    const schedule = await post("/schedules/import", {
        userId: userId,
        busyBlocks: null,
        icsContent: content
    });

    form.reset();

    showMessage(
        `Calendar imported. ` +
        `${schedule.busyBlocks.length} busy blocks saved.`
    );
});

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

// Add another manual busy time.
element("addBusyBlock").addEventListener("click", () => {
    duplicateEntry(
        "busyBlockEntries",
        ".busy-block",
        "Remove Time"
    );
});

// Submit manually entered busy blocks.
handleForm("busyBlockForm", async form => {
    const userId = readId("scheduleUserId");

    const entries = document.querySelectorAll(".busy-block");

    const busyBlocks = [];

    for (const entry of entries) {
        const start = entry.querySelector(
            '[name="start"]'
        ).value;

        const end = entry.querySelector(
            '[name="end"]'
        ).value;

        validateTimeRange(start, end);

        busyBlocks.push({
            start: start,
            end: end
        });
    }

    // Confirm replacement of existing schedule information.
    const confirmed = confirm(
        `Replace all existing busy times for user ${userId}, ` +
        "including saved class meetings, with the entered times?"
    );

    if (!confirmed) {
        return;
    }

    await post("/schedules/import", {
        userId: userId,
        busyBlocks: busyBlocks,
        icsContent: null
    });

    form.reset();

    resetEntries(".busy-block");

    showMessage("Busy times saved successfully.");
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