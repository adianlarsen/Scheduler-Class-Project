// Shared API communication and utility functions.

const API_BASE = "/api";

// Send an HTTP request to the backend.
async function request(endpoint, method = "GET", body = null) {
    const options = {
        method: method,
        headers: {
            "Accept": "application/json"
        }
    };

    // Only include a JSON body when data is provided.
    if (body !== null) {
        options.headers["Content-Type"] = "application/json";
        options.body = JSON.stringify(body);
    }

    let response;

    try {
        response = await fetch(API_BASE + endpoint, options);
    } catch {
        throw new Error("Unable to connect to the server. Check your connection and try again.");
    }

    // Some endpoints return an empty response.
    const text = await response.text();

    let data = null;

    if (text) {
        try {
            data = JSON.parse(text);
        } catch {
            data = text;
        }
    }

    // Display understandable API errors.
    if (!response.ok) {
        const messages = {
            400: "Please check the information you entered.",
            401: "Please sign in before continuing.",
            403: "You do not have permission to perform this action.",
            404: "The requested item could not be found.",
            409: "This action conflicts with existing information.",
            422: "Some information is invalid. Please review your entries.",
            429: "Too many requests. Please wait and try again.",
            500: "An unexpected server error occurred. Please try again.",
            502: "An external service could not be reached.",
            503: "This service is temporarily unavailable.",
            504: "The request took too long. Please try again."
        };

        let message = messages[response.status]
            ?? `Request failed (${response.status}).`;

        // Preserve helpful backend validation messages.
        if (response.status < 500) {
            if (data?.errors && typeof data.errors === "object") {
                message = Object.values(data.errors)
                    .flat()
                    .join(" ") || message;
            } else if (typeof data?.detail === "string") {
                message = data.detail;
            } else if (typeof data?.message === "string") {
                message = data.message;
            } else if (
                typeof data === "string" &&
                data.trim() &&
                data.length < 400 &&
                !data.trim().startsWith("<")
            ) {
                message = data;
            } else if (typeof data?.title === "string") {
                message = data.title;
            }
        }

        const error = new Error(message);
        error.status = response.status;
        throw error;
    }

    return data;
}

// GET request.
export function get(endpoint) {
    return request(endpoint);
}

// POST request.
export function post(endpoint, data) {
    return request(endpoint, "POST", data);
}

// PATCH request.
export function patch(endpoint, data) {
    return request(endpoint, "PATCH", data);
}

// DELETE request.
export function remove(endpoint) {
    return request(endpoint, "DELETE");
}

// Retrieve an HTML element by ID.
export function element(id) {
    return document.getElementById(id);
}

// Display a success or error message.
export function showMessage(message, type = "success") {
    let box = element("message");

    if (!box) {
        const container = document.querySelector("main");

        if (!container) {
            console.warn(message);
            return;
        }

        box = document.createElement("div");
        box.id = "message";
        container.prepend(box);
    }

    const allowedTypes = ["success", "error", "info"];

    if (!allowedTypes.includes(type)) {
        type = "info";
    }

    box.setAttribute(
        "role",
        type === "error" ? "alert" : "status"
    );

    box.setAttribute(
        "aria-live",
        type === "error" ? "assertive" : "polite"
    );

    box.className = `message ${type}`;
    box.textContent = message ?? "";

    if (!message) {
        return;
    }

    const reducedMotion = window.matchMedia(
        "(prefers-reduced-motion: reduce)"
    ).matches;

    box.scrollIntoView({
        behavior: reducedMotion ? "instant" : "smooth",
        block: "nearest"
    });
}

// Remove the previous message.
export function clearMessage() {
    const box = element("message");

    if (box) {
        box.textContent = "";
        box.className = "message";
    }
}

// Read and validate an ID from an input.
export function readId(id) {
    const value = Number(element(id).value);

    if (!Number.isInteger(value) || value <= 0) {
        throw new Error("Enter a valid positive ID.");
    }

    return value;
}

// Store the selected user ID for the current browser tab.
export function setUserId(id) {
    sessionStorage.setItem("userId", String(id));
}

// Retrieve the selected user ID.
export function getUserId() {
    return Number(sessionStorage.getItem("userId")) || null;
}

// Store the currently selected group.
export function setGroupId(id) {
    sessionStorage.setItem("groupId", String(id));
}

// Retrieve the selected group.
export function getGroupId() {
    return Number(sessionStorage.getItem("groupId")) || null;
}

// Clear selected profile information.
export function clearProfile() {
    sessionStorage.removeItem("userId");
    sessionStorage.removeItem("groupId");
}

// Automatically fill an input when a saved ID exists.
export function fillInput(id, value) {
    const input = element(id);

    if (input && value) {
        input.value = value;
    }
}

// Convert a date into a readable format.
export function formatDate(date) {
    if (!date) {
        return "Not specified";
    }

    return new Date(date).toLocaleString();
}

// Convert a date into the format used by datetime-local.
export function toDateTimeInput(value) {
    const date = new Date(value);

    const pad = number => String(number).padStart(2, "0");

    return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-` +
           `${pad(date.getDate())}T${pad(date.getHours())}:` +
           `${pad(date.getMinutes())}`;
}

// Make sure the end time occurs after the start time.
export function validateTimeRange(start, end) {
    if (!start || !end) {
        throw new Error("Both start and end times are required.");
    }

    const startDate = new Date(start);
    const endDate = new Date(end);

    if (isNaN(startDate) || isNaN(endDate) || endDate <= startDate) {
        throw new Error("The end time must be after the start time.");
    }
}

// Retrieve selected IDs from a multiple-selection input.
export function selectedIds(id) {
    const select = element(id);

    return Array.from(select.selectedOptions)
        .map(option => Number(option.value));
}

// Populate a selection box with group members.
export function populateMembers(id, members) {
    const select = element(id);

    select.replaceChildren();

    for (const member of members ?? []) {
        if (!member) {
            continue;
        }

        const option = document.createElement("option");

        option.value = member.id;
        option.textContent = `${member.name} (ID: ${member.id})`;

        select.appendChild(option);
    }
}

// Connect a form to an asynchronous function.
export function handleForm(id, callback) {
    const form = element(id);

    form.addEventListener("submit", async event => {
        event.preventDefault();

        if (form.dataset.busy === "true") {
            return;
        }

        const button = form.querySelector('button[type="submit"]');

        form.dataset.busy = "true";

        if (button) {
            button.disabled = true;
        }

        clearMessage();

        try {
            await callback(form);
        } catch (error) {
            showMessage(error.message, "error");
        } finally {
            form.dataset.busy = "false";

            if (button) {
                button.disabled = false;
            }
        }
    });
}


// Send a PUT request to update existing information.
export function put(endpoint, data) {
    return request(endpoint, "PUT", data);
}

// Remove a previously selected group.
export function clearGroup() {
    sessionStorage.removeItem("groupId");
}

// Replace manual group ID inputs with group selectors.
// Manual entry remains available when no profile is loaded.
export async function setupGroupSelectors(ids) {
    const userId = getUserId();

    if (!userId) {
        return [];
    }

    try {
        const groups = await get(`/users/${userId}/groups`);

        if (!groups.length) {
            showMessage(
                "Join or create a group to access group features.",
                "info"
            );

            return [];
        }

        const savedGroup = getGroupId();

        const selected = groups.some(g => g.id === savedGroup)
            ? savedGroup
            : groups[0].id;

        for (const id of ids) {
            const original = element(id);

            if (!original) {
                continue;
            }

            const select = document.createElement("select");

            select.id = id;
            select.name = original.name || "groupId";
            select.required = true;

            for (const group of groups) {
                const option = document.createElement("option");

                option.value = group.id;

                option.textContent =
                    `${group.name} (${group.memberCount} members)`;

                option.defaultSelected = group.id === selected;

                select.appendChild(option);
            }

            select.value = String(selected);

            const label = document.querySelector(
                `label[for="${id}"]`
            );

            if (label) {
                label.textContent = "Group";
            }

            original.replaceWith(select);
        }

        setGroupId(selected);

        return groups;
    } catch (error) {
        showMessage(error.message, "error");

        return [];
    }
}

// Fill profile inputs using the currently selected profile.
export function applyCurrentProfile(ids) {
    const userId = getUserId();

    if (!userId) {
        return;
    }

    for (const id of ids) {
        const input = element(id);

        if (input) {
            input.value = userId;
            input.defaultValue = String(userId);
            input.readOnly = true;
        }
    }
}
