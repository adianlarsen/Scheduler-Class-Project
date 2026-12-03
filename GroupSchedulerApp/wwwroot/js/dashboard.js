// Dashboard information and overview statistics.

import {
    get,
    element,
    getUserId,
    setGroupId,
    toDateTimeInput
} from "./api.js";

let currentUser = null;
let requestVersion = 0;

// Display the current date.
function displayDate() {
    element("dashboardDate").textContent =
        new Date().toLocaleDateString("en-US", {
            weekday: "long",
            month: "long",
            day: "numeric",
            year: "numeric"
        });
}

// Create a text element safely.
function createText(tag, text, className = "") {
    const node = document.createElement(tag);

    node.textContent = text;

    if (className) {
        node.className = className;
    }

    return node;
}

// Create a consistent empty state.
function displayEmpty(container, message) {
    container.replaceChildren();

    container.appendChild(
        createText("p", message, "empty-state")
    );
}

// Display a readable date and time.
function readableDate(value) {
    return new Date(value).toLocaleString("en-US", {
        month: "short",
        day: "numeric",
        hour: "numeric",
        minute: "2-digit"
    });
}

// Retrieve upcoming calendar events.
async function getUpcomingEvents(userId) {
    const start = new Date();

    const end = new Date(start);

    end.setDate(end.getDate() + 7);

    const parameters = new URLSearchParams({
        start: toDateTimeInput(start),
        end: toDateTimeInput(end)
    });

    const events = await get(
        `/calendar/user/${userId}?${parameters}`
    );

    return events
        .filter(event =>
            event.eventType !== "Task" &&
            new Date(event.end) > start
        )
        .sort((a, b) =>
            new Date(a.start) - new Date(b.start)
        );
}

// Retrieve task information for every group.
async function getGroupTasks(groups) {
    const results = await Promise.allSettled(
        groups.map(async group => {
            const board = await get(
                `/tasks/group/${group.id}`
            );

            return {
                group,
                board
            };
        })
    );

    const tasks = [];

    let failedGroups = 0;

    const columns = [
        ["toDo", "To Do"],
        ["inProgress", "In Progress"],
        ["review", "Review"],
        ["done", "Done"]
    ];

    for (const result of results) {
        if (result.status === "rejected") {
            failedGroups++;
            continue;
        }

        const { group, board } = result.value;

        for (const [property, status] of columns) {
            for (const task of board[property] ?? []) {
                tasks.push({
                    ...task,
                    groupName: group.name,
                    groupId: group.id,
                    boardStatus: status
                });
            }
        }
    }

    return {
        tasks,
        failedGroups
    };
}

// Update meeting and work session statistics.
function displayEventStatistics(events) {
    element("statMeetings").textContent =
        events.filter(event =>
            event.eventType === "Meeting"
        ).length;

    element("statSessions").textContent =
        events.filter(event =>
            event.eventType === "WorkSession"
        ).length;
}

// Display upcoming personal commitments and group events.
function displayUpcomingEvents(events) {
    const container = element("upcomingEvents");

    container.replaceChildren();

    if (!events.length) {
        displayEmpty(
            container,
            "No events scheduled in the next seven days."
        );

        return;
    }

    const labels = {
        Busy: "Personal",
        Meeting: "Meeting",
        WorkSession: "Work Session"
    };

    for (const event of events.slice(0, 6)) {
        const row = document.createElement("article");

        row.className = "dashboard-row";

        const start = new Date(event.start);

        const dateBox = document.createElement("div");

        dateBox.className = "event-date-box";

        dateBox.appendChild(
            createText(
                "span",
                start.toLocaleDateString("en-US", {
                    month: "short"
                })
            )
        );

        dateBox.appendChild(
            createText("strong", start.getDate())
        );

        const details = document.createElement("div");

        details.className = "dashboard-details";

        details.appendChild(
            createText("h3", event.title)
        );

        const time = new Date(event.start).toLocaleTimeString(
            "en-US",
            {
                hour: "numeric",
                minute: "2-digit"
            }
        );

        const endTime = new Date(event.end).toLocaleTimeString(
            "en-US",
            {
                hour: "numeric",
                minute: "2-digit"
            }
        );

        details.appendChild(
            createText("p", `${time} – ${endTime}`)
        );

        if (event.groupName) {
            details.appendChild(
                createText(
                    "p",
                    event.groupName,
                    "dashboard-muted"
                )
            );
        }

        const badge = createText(
            "span",
            labels[event.eventType] || "Event",
            `dashboard-badge type-${event.eventType.toLowerCase()}`
        );

        row.append(dateBox, details, badge);

        container.appendChild(row);
    }
}

// Display overdue and upcoming unfinished tasks.
function displayDeadlines(tasks) {
    const container = element("upcomingDeadlines");

    container.replaceChildren();

    const deadlines = tasks
        .filter(task =>
            task.date &&
            task.boardStatus !== "Done"
        )
        .sort((a, b) =>
            new Date(a.date) - new Date(b.date)
        );

    if (!deadlines.length) {
        displayEmpty(
            container,
            "No outstanding task deadlines."
        );

        return;
    }

    const now = new Date();

    for (const task of deadlines.slice(0, 6)) {
        const row = document.createElement("article");

        row.className = "dashboard-row";

        const details = document.createElement("div");

        details.className = "dashboard-details";

        const link = document.createElement("a");

        link.href = "tasks.html";
        link.className = "dashboard-task-link";
        link.textContent = task.name;

        link.addEventListener("click", () => {
            setGroupId(task.groupId);
        });

        details.appendChild(link);

        details.appendChild(
            createText("p", task.groupName)
        );

        const overdue = new Date(task.date) < now;

        details.appendChild(
            createText(
                "p",
                `Due ${readableDate(task.date)}`,
                overdue ? "deadline-overdue" : ""
            )
        );

        const badge = createText(
            "span",
            overdue ? "Overdue" : task.priority || "Medium",
            overdue
                ? "dashboard-badge type-overdue"
                : "dashboard-badge type-priority"
        );

        row.append(details, badge);

        container.appendChild(row);
    }
}

// Calculate the task completion percentage.
function displayProgress(tasks) {
    const todo = tasks.filter(
        task => task.boardStatus === "To Do"
    ).length;

    const inProgress = tasks.filter(
        task => task.boardStatus === "In Progress"
    ).length;

    const review = tasks.filter(
        task => task.boardStatus === "Review"
    ).length;

    const done = tasks.filter(
        task => task.boardStatus === "Done"
    ).length;

    const total = tasks.length;

    const percentage = total === 0
        ? 0
        : Math.round((done / total) * 100);

    element("statTasks").textContent = total - done;

    element("todoCount").textContent = todo;
    element("inProgressCount").textContent = inProgress;
    element("reviewCount").textContent = review;
    element("doneCount").textContent = done;

    element("taskProgress").value = percentage;

    element("progressPercentage").textContent =
        total === 0 ? "—" : `${percentage}%`;

    element("progressDescription").textContent =
        total === 0
            ? "Create a task to begin tracking progress."
            : `${done} of ${total} group tasks completed.`;
}

// Display the selected user's group memberships.
function displayGroups(groups) {
    const container = element("dashboardGroups");

    container.replaceChildren();

    element("statGroups").textContent = groups.length;

    if (!groups.length) {
        displayEmpty(
            container,
            "Create or join a group to get started."
        );

        return;
    }

    for (const group of groups) {
        const row = document.createElement("div");

        row.className = "dashboard-row";

        const icon = createText(
            "span",
            group.name.substring(0, 2).toUpperCase(),
            "group-initials"
        );

        const details = document.createElement("div");

        details.className = "dashboard-details";

        details.appendChild(
            createText("h3", group.name)
        );

        details.appendChild(
            createText(
                "p",
                `${group.memberCount} members · Group ${group.id}`
            )
        );

        const actions = document.createElement("div");

        actions.className = "button-group";

        const tasks = createText(
            "a",
            "Task Board",
            "btn btn-secondary btn-small"
        );

        tasks.href = "tasks.html";

        const meetings = createText(
            "a",
            "Meetings",
            "btn btn-small"
        );

        meetings.href = "meetings.html";

        for (const link of [tasks, meetings]) {
            link.addEventListener("click", () => {
                setGroupId(group.id);
            });
        }

        actions.append(tasks, meetings);

        row.append(icon, details, actions);

        container.appendChild(row);
    }
}

// Clear previously displayed information.
function resetDashboardData() {
    const fields = [
        "statGroups",
        "statMeetings",
        "statTasks",
        "statSessions",
        "todoCount",
        "inProgressCount",
        "reviewCount",
        "doneCount",
        "progressPercentage"
    ];

    for (const id of fields) {
        element(id).textContent = "—";
    }

    element("taskProgress").value = 0;

    element("progressDescription").textContent =
        "Loading task information...";

    element("upcomingEvents").replaceChildren();
    element("upcomingDeadlines").replaceChildren();
    element("dashboardGroups").replaceChildren();
}

// Retrieve and display personalized information.
export async function loadDashboard(user) {
    if (!user) {
        return;
    }

    currentUser = user;

    const version = ++requestVersion;

    resetDashboardData();
    displayDate();

    const firstName = user.name.trim().split(/\s+/)[0];

    element("dashboardGreeting").textContent =
        `Welcome back, ${firstName}`;

    element("dashboardContent").hidden = false;

    element("dashboardStatus").textContent =
        "Loading your dashboard...";

    element("refreshDashboard").disabled = true;

    const warnings = [];

    try {
        const [groupResult, eventResult] =
            await Promise.allSettled([
                get(`/users/${user.id}/groups`),
                getUpcomingEvents(user.id)
            ]);

        if (version !== requestVersion ||
            getUserId() !== user.id) {
            return;
        }

        if (eventResult.status === "fulfilled") {
            displayUpcomingEvents(eventResult.value);

            displayEventStatistics(eventResult.value);
        } else {
            warnings.push("Calendar information is unavailable.");

            displayEmpty(
                element("upcomingEvents"),
                "Unable to retrieve calendar events."
            );
        }

        if (groupResult.status === "fulfilled") {
            const groups = groupResult.value;

            displayGroups(groups);

            const results = await getGroupTasks(groups);

            if (version !== requestVersion ||
                getUserId() !== user.id) {
                return;
            }

            if (results.failedGroups > 0) {
                warnings.push(
                    `Could not load ${results.failedGroups} task boards. ` +
                    "Task totals may be incomplete."
                );
            }

            if (groups.length > 0 &&
                results.failedGroups === groups.length) {
                element("progressDescription").textContent =
                    "Task information unavailable.";

                displayEmpty(
                    element("upcomingDeadlines"),
                    "Unable to retrieve deadlines."
                );
            } else {
                displayDeadlines(results.tasks);

                displayProgress(results.tasks);
            }

        } else {
            warnings.push("Group information is unavailable.");

            displayEmpty(
                element("dashboardGroups"),
                "Unable to retrieve groups."
            );

            displayEmpty(
                element("upcomingDeadlines"),
                "Unable to retrieve deadlines."
            );

            element("progressDescription").textContent =
                "Task information unavailable.";
        }

        element("dashboardStatus").textContent =
            warnings.join(" ");

    } catch (error) {
        if (version === requestVersion) {
            element("dashboardStatus").textContent =
                "Unable to refresh the dashboard.";
        }
    } finally {
        if (version === requestVersion) {
            element("refreshDashboard").disabled = false;
        }
    }
}

// Remove dashboard information when switching profiles.
export function clearDashboard() {
    requestVersion++;

    currentUser = null;

    resetDashboardData();

    element("dashboardContent").hidden = true;

    element("dashboardGreeting").textContent = "Dashboard";

    element("dashboardStatus").textContent = "";
}

// Manually refresh dashboard information.
element("refreshDashboard").addEventListener("click", () => {
    if (currentUser) {
        loadDashboard(currentUser);
    }
});

// Refresh information when returning from another page.
window.addEventListener("pageshow", event => {
    if (!event.persisted) {
        return;
    }

    if (currentUser && getUserId() === currentUser.id) {
        loadDashboard(currentUser);
    } else {
        window.location.reload();
    }
});

displayDate();
