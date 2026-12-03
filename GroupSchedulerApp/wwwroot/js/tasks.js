// Task creation and Kanban board management.

import {
    put,
    remove,
    setupGroupSelectors,
    toDateTimeInput,
    get,
    post,
    patch,
    element,
    showMessage,
    getGroupId,
    setGroupId,
    fillInput,
    readId,
    handleForm,
    formatDate,
    selectedIds,
    populateMembers
} from "./api.js";

// Task statuses in the order required by the backend.
const statuses = [
    "ToDo",
    "InProgress",
    "Review",
    "Done"
];

// Corresponding JSON properties and HTML containers.
const columns = [
    { property: "toDo", container: "toDoTasks" },
    { property: "inProgress", container: "inProgressTasks" },
    { property: "review", container: "reviewTasks" },
    { property: "done", container: "doneTasks" }
];

let currentGroupId = null;
let editingTaskId = null;
let loadVersion = 0;

fillInput("boardGroupId", getGroupId());
fillInput("taskGroupId", getGroupId());

// Create an individual task card.
function createTaskCard(task, statusIndex, groupId) {
    const template = element("taskCardTemplate");

    const card = template.content.cloneNode(true);

    const priority = card.querySelector(".task-priority");

    priority.textContent = task.priority || "Medium";

    const priorityClass = String(task.priority || "Medium")
        .toLowerCase();

    if (["low", "medium", "high"].includes(priorityClass)) {
        priority.classList.add(priorityClass);
    }

    card.querySelector(".task-name").textContent = task.name;

    card.querySelector(".task-id").textContent =
        `Task ID: ${task.id}`;

    card.querySelector(".task-description").textContent =
        task.description || "No description provided.";

    card.querySelector(".task-due-date").textContent =
        `Due: ${formatDate(task.date)}`;

    card.querySelector(".task-hours").textContent =
        `Estimated hours: ${task.estimatedHours}`;

    const memberNames = (task.members ?? [])
        .filter(Boolean)
        .map(member => member.name)
        .join(", ");

    card.querySelector(".task-members").textContent =
        `Assigned to: ${memberNames || "Unassigned"}`;

    const previous = card.querySelector(".previous-status");
    const next = card.querySelector(".next-status");

    // Prevent moving before ToDo or beyond Done.
    previous.disabled = statusIndex === 0;
    next.disabled = statusIndex === statuses.length - 1;

    async function moveTask(newIndex) {
        previous.disabled = true;
        next.disabled = true;

        try {
            await patch(`/tasks/${task.id}/status`, {
                status: statuses[newIndex]
            });

            if (currentGroupId === groupId) {
                await loadBoard(groupId);

                showMessage("Task status updated successfully.");
            }
        } catch (error) {
            showMessage(error.message, "error");

            previous.disabled = statusIndex === 0;
            next.disabled = statusIndex === statuses.length - 1;
        }
    }

    previous.addEventListener("click", () => {
        moveTask(statusIndex - 1);
    });

    next.addEventListener("click", () => {
        moveTask(statusIndex + 1);
    });

    // Task management controls.
    const actions = document.createElement("div");

    actions.className = "button-group task-actions";

    const editButton = document.createElement("button");

    editButton.type = "button";
    editButton.className = "btn btn-secondary btn-small";
    editButton.textContent = "Edit";

    editButton.addEventListener("click", async () => {
        try {
            await editTask(task.id);
        } catch (error) {
            showMessage(error.message, "error");
        }
    });

    const deleteButton = document.createElement("button");

    deleteButton.type = "button";
    deleteButton.className = "btn btn-danger btn-small";
    deleteButton.textContent = "Delete";

    deleteButton.addEventListener("click", async () => {
        if (!confirm(`Delete "${task.name}"?`)) {
            return;
        }

        deleteButton.disabled = true;

        try {
            await remove(`/tasks/${task.id}`);

            if (editingTaskId === task.id) {
                resetTaskForm();
            }

            await loadBoard(groupId);

            showMessage("Task deleted successfully.");
        } catch (error) {
            showMessage(error.message, "error");
        } finally {
            deleteButton.disabled = false;
        }
    });

    actions.append(editButton, deleteButton);

    card.querySelector(".task-card").appendChild(actions);

    return card;
}

// Render all four columns.
function displayBoard(board, groupId) {
    columns.forEach((column, index) => {
        const container = element(column.container);

        container.replaceChildren();

        const tasks = board[column.property] ?? [];

        if (tasks.length === 0) {
            const message = document.createElement("p");

            message.className = "empty-state";
            message.textContent = "No tasks.";

            container.appendChild(message);

            return;
        }

        for (const task of tasks) {
            const card = createTaskCard(task, index, groupId);

            container.appendChild(card);
        }
    });
}

// Retrieve tasks and members for a group.
async function loadBoard(groupId) {
    const version = ++loadVersion;

    const [board, group] = await Promise.all([
        get(`/tasks/group/${groupId}`),
        get(`/groups/${groupId}`)
    ]);

    // Ignore an older request if another group was loaded.
    if (version !== loadVersion) {
        return;
    }

    currentGroupId = groupId;

    setGroupId(groupId);

    element("boardGroupId").value = groupId;
    element("taskGroupId").value = groupId;

    populateMembers("taskMembers", group.members);

    displayBoard(board, groupId);
}

// Load a task board manually.
handleForm("loadTasksForm", async () => {
    const groupId = readId("boardGroupId");

    await loadBoard(groupId);

    showMessage("Task board loaded successfully.");
});

// Clear previous selections when changing group IDs.
element("taskGroupId").addEventListener("input", () => {
    element("taskMembers").replaceChildren();
});

// Create a new task.
handleForm("createTaskForm", async form => {
    const groupId = readId("taskGroupId");

    if (groupId !== currentGroupId) {
        await loadBoard(groupId);

        showMessage(
            "Group loaded. Select the assigned members and submit again.",
            "info"
        );

        return;
    }

    const name = element("taskName").value.trim();

    const description = element("taskDescription").value.trim();

    const date = element("taskDate").value || null;
    const priority = element("taskPriority").value;

    const estimatedHours = Number(
        element("estimatedHours").value
    );

    const meetingInput = element("taskMeetingId").value;

    const meetingId = meetingInput
        ? readId("taskMeetingId")
        : null;

    const memberIds = selectedIds("taskMembers");

    if (!name) {
        throw new Error("Enter a task name.");
    }

    if (!Number.isFinite(estimatedHours) || estimatedHours < 0) {
        throw new Error("Enter a valid number of hours.");
    }

    const wasEditing = editingTaskId !== null;

    const taskData = {
        groupId: groupId,
        name: name,
        description: description,
        date: date,
        priority: priority,
        estimatedHours: estimatedHours,
        meetingId: meetingId,
        memberIds: memberIds
    };

    const task = wasEditing
        ? await put(`/tasks/${editingTaskId}`, taskData)
        : await post("/tasks", taskData);

    resetTaskForm();

    fillInput("taskGroupId", groupId);

    try {
        await loadBoard(groupId);

        showMessage(
            `Task "${task.name}" ${wasEditing ? "updated" : "created"} successfully.`
        );
    } catch {
        showMessage(
            "Task saved, but the board could not refresh. Reload it.",
            "error"
        );
    }
});

// Automatically load the previously selected group.
async function restoreBoard() {
    const groupId = getGroupId();

    if (!groupId) {
        return;
    }

    try {
        await loadBoard(groupId);
    } catch (error) {
        showMessage(error.message, "error");
    }
}

// Load task information into the existing task form.
async function editTask(taskId) {
    const task = await get(`/tasks/${taskId}`);

    if (task.groupId !== currentGroupId) {
        throw new Error("Load the task's group first.");
    }

    editingTaskId = task.id;

    element("taskFormTitle").textContent = "Edit Task";

    element("taskName").value = task.name;
    element("taskDescription").value = task.description || "";

    element("taskDate").value = task.date
        ? toDateTimeInput(task.date)
        : "";

    element("taskPriority").value = task.priority || "Medium";

    element("estimatedHours").value = task.estimatedHours;

    element("taskMeetingId").value = task.meetingId ?? "";

    element("taskGroupId").value = task.groupId;
    element("taskGroupId").disabled = true;

    const assigned = new Set(
        (task.members ?? [])
            .filter(Boolean)
            .map(member => member.id)
    );

    for (const option of element("taskMembers").options) {
        option.selected = assigned.has(Number(option.value));
    }

    element("saveTaskButton").textContent = "Save Changes";

    element("cancelTaskEdit").hidden = false;

    element("createTaskForm").scrollIntoView({
        behavior: "smooth",
        block: "center"
    });

    element("taskName").focus();
}

// Restore the task creation form.
function resetTaskForm() {
    editingTaskId = null;

    element("createTaskForm").reset();

    element("taskGroupId").disabled = false;
    element("taskFormTitle").textContent = "Create Task";
    element("saveTaskButton").textContent = "Create Task";
    element("cancelTaskEdit").hidden = true;

    fillInput("taskGroupId", currentGroupId);
}

element("cancelTaskEdit").addEventListener(
    "click",
    resetTaskForm
);

// Initialize group dropdowns and the selected board.
async function initializeTasks() {
    await setupGroupSelectors([
        "boardGroupId",
        "taskGroupId"
    ]);

    for (const id of ["boardGroupId", "taskGroupId"]) {
        element(id).addEventListener("change", async () => {
            try {
                const selected = readId(id);

                resetTaskForm();

                await loadBoard(selected);
            } catch (error) {
                showMessage(error.message, "error");
            }
        });
    }

    await restoreBoard();
}

initializeTasks();
