// Schedule import and Canvas course management.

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

fillInput("scheduleUserId", getUserId());

// Retrieve courses from Canvas.
element("loadCanvasCourses").addEventListener("click", async () => {
    const button = element("loadCanvasCourses");
    const container = element("canvasCourseList");

    button.disabled = true;
    button.textContent = "Loading...";

    try {
        const courses = await get("/canvas/courses");

        container.replaceChildren();

        if (!courses.length) {
            container.textContent = "No Canvas courses found.";
            return;
        }

        for (const course of courses) {
            const item = document.createElement("div");
            item.className = "course-item";

            const name = document.createElement("h3");
            name.textContent = course.name;

            const code = document.createElement("p");
            code.textContent = course.courseCode || "No course code";

            const id = document.createElement("p");
            id.textContent = `Canvas ID: ${course.canvasCourseId}`;

            const useCourse = document.createElement("button");

            useCourse.type = "button";
            useCourse.className = "btn btn-secondary btn-small";
            useCourse.textContent = "Use Class Name";

            useCourse.addEventListener("click", () => {
                let input = Array.from(
                    document.querySelectorAll('[name="className"]')
                ).find(field => !field.value.trim());

                if (!input) {
                    const entry = addClassEntry();

                    input = entry.querySelector('[name="className"]');
                }

                input.value = course.name;
                input.focus();

                showMessage("Enter the meeting days and times for this class.");
            });

            item.append(name, code, id, useCourse);

            container.appendChild(item);
        }

        showMessage("Canvas courses loaded successfully.");
    } catch (error) {
        showMessage(error.message, "error");
    } finally {
        button.disabled = false;
        button.textContent = "Load Canvas Courses";
    }
});

// Read an uploaded ICS file and send its contents to the backend.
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

    const confirmed = confirm(
        `Replace the existing busy times for user ${userId} ` +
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
        `Calendar imported. ${schedule.busyBlocks.length} busy blocks saved.`
    );
});

// Create another entry based on an existing form section.
function duplicateEntry(containerId, selector, buttonText) {
    const container = element(containerId);

    const original = container.querySelector(selector);
    const copy = original.cloneNode(true);

    // Clear the values copied from the original entry.
    for (const input of copy.querySelectorAll("input")) {
        if (input.type === "checkbox") {
            input.checked = false;
        } else {
            input.value = "";
        }
    }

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

// Add another recurring class.
function addClassEntry() {
    return duplicateEntry(
        "classEntries",
        ".class-entry",
        "Remove Class"
    );
}

element("addClass").addEventListener("click", () => {
    addClassEntry();
});

// Submit recurring class information.
handleForm("classTimesForm", async form => {
    const userId = readId("scheduleUserId");

    const semesterStart = element("semesterStart").value;
    const semesterEnd = element("semesterEnd").value;

    if (semesterEnd < semesterStart) {
        throw new Error("Check the semester dates.");
    }

    const classes = [];

    const entries = document.querySelectorAll(".class-entry");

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

        if (!name) {
            throw new Error("Enter a name for every class.");
        }

        if (days.length === 0) {
            throw new Error(`Select meeting days for ${name}.`);
        }

        if (endTime <= startTime) {
            throw new Error(`Check the time range for ${name}.`);
        }

        classes.push({
            name: name,
            days: days,
            startTime: startTime,
            endTime: endTime
        });
    }

    const result = await post("/schedules/class-times", {
        userId: userId,
        semesterStart: semesterStart,
        semesterEnd: semesterEnd,
        classes: classes
    });

    form.reset();

    // Keep only the original class entry.
    document.querySelectorAll(".class-entry")
        .forEach((entry, index) => {
            if (index > 0) {
                entry.remove();
            }
        });

    showMessage(
        `${result.blocksAdded} class meetings added. ` +
        `${result.totalBlocks} total busy blocks saved.`
    );
});

// Add another manual busy time.
element("addBusyBlock").addEventListener("click", () => {
    duplicateEntry(
        "busyBlockEntries",
        ".busy-block",
        "Remove Time"
    );
});

// Save manually entered busy times.
handleForm("busyBlockForm", async form => {
    const userId = readId("scheduleUserId");

    const entries = document.querySelectorAll(".busy-block");

    const busyBlocks = [];

    for (const entry of entries) {
        const start = entry.querySelector('[name="start"]').value;
        const end = entry.querySelector('[name="end"]').value;

        validateTimeRange(start, end);

        busyBlocks.push({
            start: start,
            end: end
        });
    }

    const confirmed = confirm(
        `Replace all existing busy times for user ${userId} ` +
        "with the entered times?"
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

    document.querySelectorAll(".busy-block")
        .forEach((entry, index) => {
            if (index > 0) {
                entry.remove();
            }
        });

    showMessage("Busy times saved successfully.");
});