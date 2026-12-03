// Shared Canvas authentication controls.

import {
    get,
    element,
    showMessage
} from "./api.js";

// Retrieve the current Canvas connection status.
export async function getCanvasStatus() {
    return await get("/auth/status");
}

// Update the Canvas interface.
export async function initializeCanvasAuth() {
    const loginButton = element("canvasLogin");
    const logoutButton = element("canvasLogout");
    const statusText = element("canvasStatus");
    const courseButton = element("loadCanvasCourses");

    if (!loginButton || !logoutButton || !statusText) {
        return;
    }

    loginButton.disabled = true;

    if (courseButton) {
        courseButton.disabled = true;
    }

    try {
        const status = await getCanvasStatus();

        if (!status.configured) {
            statusText.textContent =
                "Canvas integration is awaiting configuration.";

            loginButton.disabled = true;
            logoutButton.hidden = true;

            return;
        }

        if (status.connected) {
            statusText.textContent =
                `Connected to Canvas as ${status.name}.`;

            loginButton.hidden = true;
            logoutButton.hidden = false;

            if (courseButton) {
                courseButton.disabled = false;
            }
        } else {
            statusText.textContent =
                "Connect your Canvas account to retrieve courses.";

            loginButton.hidden = false;
            loginButton.disabled = false;
            logoutButton.hidden = true;
        }
    } catch (error) {
        statusText.textContent =
            "Unable to check the Canvas connection.";

        showMessage(error.message, "error");
    }

    // Redirect to the backend's OAuth endpoint.
    loginButton.onclick = () => {
        window.location.assign("/api/auth/login");
    };

    // Disconnect the current Canvas account.
    logoutButton.onclick = async () => {
        logoutButton.disabled = true;

        try {
            await disconnectCanvas();

            window.location.assign("/index.html?canvas=disconnected");
        } catch (error) {
            showMessage(error.message, "error");
        } finally {
            logoutButton.disabled = false;
        }
    };

    // Display the result of a Canvas redirect.
    const parameters = new URLSearchParams(
        window.location.search
    );

    const result = parameters.get("canvas");

    if (result === "connected") {
        showMessage("Canvas connected successfully.");
    } else if (result === "error") {
        showMessage(
            "Canvas authorization was unsuccessful.",
            "error"
        );
    } else if (result === "disconnected") {
        showMessage("Canvas disconnected.");
    }

    if (result) {
        parameters.delete("canvas");

        const query = parameters.toString();

        history.replaceState(
            {},
            "",
            window.location.pathname +
                (query ? `?${query}` : "")
        );
    }
}

// Disconnect the server-side Canvas connection.
export async function disconnectCanvas() {
    const response = await fetch("/api/auth/logout", {
        method: "POST",
        headers: {
            "X-Requested-With": "XMLHttpRequest"
        }
    });

    if (!response.ok) {
        throw new Error("Unable to disconnect Canvas.");
    }
}