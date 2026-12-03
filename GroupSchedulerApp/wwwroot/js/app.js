import {
    loadDashboard,
    clearDashboard
} from "./dashboard.js";

// Dashboard and user profile management.

import {
    get,
    post,
    element,
    showMessage,
    clearProfile,
    getUserId,
    setUserId,
    readId,
    handleForm
} from "./api.js";

import {
    initializeCanvasAuth,
    disconnectCanvas
} from "./canvasAuth.js";

// Display the selected user's information.
function displayUser(user) {
    element("currentUserName").textContent = user.name;
    element("currentUserEmail").textContent = user.email;
    element("currentUserId").textContent = user.id;

    element("currentUserCard").hidden = false;
    element("profileForms").hidden = true;

    // Clear the previous group when changing profiles.
    if (getUserId() !== user.id) {
        clearProfile();
    }

    setUserId(user.id);

    loadDashboard(user);
}

// Create a new scheduler profile.
handleForm("createUserForm", async form => {
    const name = element("name").value.trim();
    const email = element("email").value.trim();

    if (!name || !email) {
        throw new Error(
            "Enter your name and email address."
        );
    }

    const user = await post("/users", {
        name: name,
        email: email
    });

    displayUser(user);

    form.reset();

    showMessage(
        `Profile created successfully. Your user ID is ${user.id}.`
    );
});

// Retrieve an existing scheduler profile.
handleForm("loadUserForm", async form => {
    const userId = readId("userId");

    const user = await get(`/users/${userId}`);

    displayUser(user);

    form.reset();

    showMessage(`Welcome back, ${user.name}.`);
});

// Disconnect Canvas and switch scheduler profiles.
element("switchUser").addEventListener("click", async () => {
    const button = element("switchUser");

    button.disabled = true;

    try {
        // Remove the current Canvas connection.
        await disconnectCanvas();

        clearDashboard();

        // Clear stored scheduler information.
        clearProfile();

        element("currentUserName").textContent = "";
        element("currentUserEmail").textContent = "";
        element("currentUserId").textContent = "";

        element("currentUserCard").hidden = true;
        element("profileForms").hidden = false;

        // Reset the Canvas connection controls.
        await initializeCanvasAuth();

        showMessage(
            "You can now select another profile."
        );
    } catch (error) {
        showMessage(error.message, "error");
    } finally {
        button.disabled = false;
    }
});

// Restore the selected profile when returning to the dashboard.
async function restoreProfile() {
    const userId = getUserId();

    if (!userId) {
        return;
    }

    try {
        const user = await get(`/users/${userId}`);

        displayUser(user);
    } catch (error) {
        showMessage(error.message, "error");
    }
}

// Initialize the dashboard.
async function initializeDashboard() {
    await restoreProfile();

    await initializeCanvasAuth();
}

initializeDashboard();
