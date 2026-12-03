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

// Display available time blocks.
function displayAvailability(result, minMinutes) {
    const container = element("availabilityResults");

    container.replaceChildren();

    const blocks = result.freeBlocks ?? [];

    if (blocks.length === 0) {
        const message = document.createElement("p");

        message.className = "empty-state";
        message.textContent = "No common availability was found.";

        container.appendChild(message);

        return;
    }

    for (const block of blocks) {
        const template = element("availabilityTemplate");

        const item = template.content.cloneNode(true);

        const start = new Date(block.start);
        const end = new Date(block.end);

        const duration = Math.round(
            (end - start) / 60000
        );

        item.querySelector(".available-date").textContent =
            start.toLocaleDateString();

        item.querySelector(".available-time").textContent =
            `${formatDate(block.start)} - ${formatDate(block.end)} ` +
            `(${duration} minutes)`;

        const button = item.querySelector(".select-time");

        button.addEventListener("click", () => {
            // Default to the requested meeting duration.
            const meetingEnd = new Date(
                start.getTime() + minMinutes * 60000
            );

            element("meetingGroupId").value = result.groupId;

            element("meetingStart").value =
                toDateTimeInput(start);

            element("meetingEnd").value =
                toDateTimeInput(
                    meetingEnd <= end ? meetingEnd : end
                );

            element("meetingTitle").focus();

            showMessage(
                "Time selected. Enter a meeting title and confirm the times."
            );
        });

        container.appendChild(item);
    }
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
        `${result.freeBlocks.length} available time blocks found.`
    );
});

// Create a meeting.
handleForm("meetingForm", async form => {
    const groupId = readId("meetingGroupId");

    const title = element("meetingTitle").value.trim();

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
        element("meetingEnd").value = date + "T10:00";
    }
}

initializeMeetings();
