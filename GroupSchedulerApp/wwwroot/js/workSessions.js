// Work session scheduling.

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
    selectedIds,
    populateMembers,
    validateTimeRange
} from "./api.js";

let currentGroupId = null;
let loadVersion = 0;

fillInput("sessionGroupId", getGroupId());

// Populate the task selection dropdown.
function populateTasks(board) {
    const select = element("taskItemId");

    select.replaceChildren();

    const placeholder = document.createElement("option");

    placeholder.value = "";
    placeholder.textContent = "Select a task";

    select.appendChild(placeholder);

    // Combine the four task board columns.
    const tasks = [
        ...(board.toDo ?? []),
        ...(board.inProgress ?? []),
        ...(board.review ?? []),
        ...(board.done ?? [])
    ];

    if (tasks.length === 0) {
        placeholder.textContent = "No tasks available";
        return;
    }

    for (const task of tasks) {
        const option = document.createElement("option");

        option.value = task.id;
        option.textContent = `${task.name} (ID: ${task.id})`;

        select.appendChild(option);
    }
}

// Retrieve group members and tasks.
async function loadGroup(groupId) {
    const version = ++loadVersion;

    const [group, board] = await Promise.all([
        get(`/groups/${groupId}`),
        get(`/tasks/group/${groupId}`)
    ]);

    if (version !== loadVersion) {
        return;
    }

    currentGroupId = groupId;

    setGroupId(groupId);

    populateTasks(board);

    populateMembers("sessionMembers", group.members);

    element("sessionConfirmation").hidden = true;

    showMessage(`Loaded ${group.name}.`);
}

// Prevent using selections from a different group.
element("sessionGroupId").addEventListener("input", () => {
    loadVersion++;
    currentGroupId = null;

    element("taskItemId").replaceChildren();
    element("sessionMembers").replaceChildren();
    element("sessionConfirmation").hidden = true;
});

// Load the selected group.
handleForm("loadSessionGroupForm", async () => {
    const groupId = readId("sessionGroupId");

    await loadGroup(groupId);
});

// Schedule a work session.
handleForm("workSessionForm", async form => {
    if (!currentGroupId) {
        throw new Error("Load a group first.");
    }

    const taskItemId = readId("taskItemId");

    const start = element("sessionStart").value;
    const end = element("sessionEnd").value;

    const memberIds = selectedIds("sessionMembers");

    validateTimeRange(start, end);

    if (memberIds.length === 0) {
        throw new Error("Select at least one participant.");
    }

    const taskName =
        element("taskItemId").selectedOptions[0].textContent;

    const participantNames = Array.from(
        element("sessionMembers").selectedOptions
    ).map(option => option.textContent);

    element("sessionConfirmation").hidden = true;

    // The backend checks for scheduling conflicts.
    const session = await post("/work-sessions", {
        taskItemId: taskItemId,
        start: start,
        end: end,
        memberIds: memberIds
    });

    // Display the successful work session.
    element("confirmedTask").textContent = taskName;

    element("confirmedStart").textContent =
        formatDate(session.start);

    element("confirmedEnd").textContent =
        formatDate(session.end);

    element("confirmedMembers").textContent =
        participantNames.join(", ");

    element("sessionConfirmation").hidden = false;

    form.reset();

    showMessage("Work session scheduled successfully.");
});

// Restore the last selected group.
async function restoreGroup() {
    const groupId = getGroupId();

    if (!groupId) {
        return;
    }

    try {
        await loadGroup(groupId);
    } catch (error) {
        showMessage(error.message, "error");
    }
}

// Load group dropdown and automatically refresh tasks.
async function initializeWorkSessions() {
    await setupGroupSelectors(["sessionGroupId"]);

    element("sessionGroupId").addEventListener(
        "change",
        async () => {
            try {
                currentGroupId = null;

                element("taskItemId").replaceChildren();
                element("sessionMembers").replaceChildren();

                element("sessionConfirmation").hidden = true;

                const groupId = readId("sessionGroupId");

                await loadGroup(groupId);
            } catch (error) {
                showMessage(error.message, "error");
            }
        }
    );

    await restoreGroup();
}

initializeWorkSessions();
