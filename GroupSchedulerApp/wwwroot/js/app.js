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

// Display the selected user's information.
function displayUser(user) {
    element("currentUserName").textContent = user.name;
    element("currentUserEmail").textContent = user.email;
    element("currentUserId").textContent = user.id;

    element("currentUserCard").hidden = false;
    element("profileForms").hidden = true;

    // Clear the previous group if the profile changes.
    if (getUserId() !== user.id) {
        clearProfile();
    }

    setUserId(user.id);
}

// Create a new user.
handleForm("createUserForm", async form => {
    const name = element("name").value.trim();
    const email = element("email").value.trim();

    if (!name || !email) {
        throw new Error("Enter your name and email address.");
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

// Retrieve an existing user.
handleForm("loadUserForm", async form => {
    const userId = readId("userId");

    const user = await get(`/users/${userId}`);

    displayUser(user);

    form.reset();

    showMessage(`Welcome back, ${user.name}.`);
});

// Switch to a different user.
element("switchUser").addEventListener("click", () => {
    clearProfile();

    element("currentUserCard").hidden = true;
    element("profileForms").hidden = false;

    showMessage("You can now select another profile.");
});

// Restore the selected profile when returning to the homepage.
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

restoreProfile();