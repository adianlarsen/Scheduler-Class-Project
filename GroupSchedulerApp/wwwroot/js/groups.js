// Group creation, retrieval and membership management.

import {
    clearGroup,
    applyCurrentProfile,
    get,
    post,
    remove,
    element,
    showMessage,
    getUserId,
    getGroupId,
    setGroupId,
    fillInput,
    readId,
    handleForm
} from "./api.js";

// Currently selected group.
let currentGroup = null;

// Track requests so older responses do not replace newer selections.
let groupRequestVersion = 0;
let listRequestVersion = 0;

// Populate previously selected IDs.
applyCurrentProfile(["creatorUserId", "joinUserId"]);
fillInput("joinUserId", getUserId());
fillInput("lookupGroupId", getGroupId());

// =========================================
// USER GROUP RETRIEVAL
// =========================================

// Retrieve groups belonging to the current profile.
async function loadMyGroups() {
    const userId = getUserId();

    const container = element("myGroupsList");

    const version = ++listRequestVersion;

    container.replaceChildren();

    if (!userId) {
        const message = document.createElement("p");

        message.className = "empty-state";

        message.textContent =
            "Load a profile on the homepage to see your groups.";

        container.appendChild(message);

        return;
    }

    container.textContent = "Loading groups...";

    try {
        const groups = await get(`/users/${userId}/groups`);

        // Ignore an older request.
        if (version !== listRequestVersion) {
            return;
        }

        container.replaceChildren();

        if (!groups.length) {
            const message = document.createElement("p");

            message.className = "empty-state";

            message.textContent =
                "You have not joined any groups yet.";

            container.appendChild(message);

            return;
        }

        // Create a display row for each group.
        for (const group of groups) {
            const row = document.createElement("div");

            row.className = "card-header";

            const information = document.createElement("div");

            const name = document.createElement("h3");

            name.textContent = group.name;

            const details = document.createElement("p");

            details.textContent =
                `Group ID: ${group.id} | Members: ${group.memberCount}`;

            information.append(name, details);

            const button = document.createElement("button");

            button.type = "button";
            button.className = "btn btn-secondary";
            button.textContent = "View Group";

            // Load the selected group's information.
            button.addEventListener("click", async () => {
                button.disabled = true;

                try {
                    await loadGroup(group.id);

                    element("groupDetails").scrollIntoView({
                        behavior: "smooth",
                        block: "start"
                    });
                } catch (error) {
                    showMessage(error.message, "error");
                } finally {
                    button.disabled = false;
                }
            });

            row.append(information, button);

            container.appendChild(row);
        }
    } catch (error) {
        if (version !== listRequestVersion) {
            return;
        }

        container.textContent = "Unable to retrieve groups.";

        showMessage(error.message, "error");
    }
}

// Refresh the user's group list.
element("refreshGroups").addEventListener("click", async () => {
    const button = element("refreshGroups");

    button.disabled = true;

    try {
        await loadMyGroups();
    } finally {
        button.disabled = false;
    }
});

// =========================================
// GROUP DISPLAY
// =========================================

// Display a selected group and its members.
function displayGroup(group) {
    currentGroup = group;

    // Save the selected group for other pages.
    setGroupId(group.id);

    element("selectedGroupName").textContent = group.name;
    element("selectedGroupId").textContent = group.id;
    element("lookupGroupId").value = group.id;

    element("groupDetails").hidden = false;

    const members = (group.members ?? []).filter(Boolean);

    element("memberCount").textContent = members.length;

    const table = element("memberTableBody");

    table.replaceChildren();

    // Generate one table row for every member.
    for (const member of members) {
        const template = element("memberRowTemplate");

        const row = template.content.cloneNode(true);

        row.querySelector(".member-id").textContent =
            member.id;

        row.querySelector(".member-name").textContent =
            member.name;

        row.querySelector(".member-email").textContent =
            member.email;

        const removeButton = row.querySelector(
            ".remove-member"
        );

        const isCurrentUser = member.id === getUserId();

        if (isCurrentUser) {
            removeButton.textContent = "Leave Group";
        }

        // The final group member cannot be removed.
        removeButton.disabled = members.length <= 1;

        removeButton.addEventListener("click", async () => {
            const confirmed = confirm(
                isCurrentUser
                    ? `Leave ${group.name}?`
                    : `Remove ${member.name} from ${group.name}?`
            );

            if (!confirmed) {
                return;
            }

            removeButton.disabled = true;

            try {
                await remove(
                    `/groups/${group.id}/members/${member.id}`
                );

                if (isCurrentUser) {
                    if (getGroupId() === group.id) {
                        clearGroup();
                    }

                    if (currentGroup?.id === group.id) {
                        element("closeGroup").click();
                    }

                    element("lookupGroupId").value = "";

                    await loadMyGroups();

                    showMessage("You have left the group.");

                    return;
                }

                showMessage("Member removed successfully.");

                // Refresh membership information.
                if (currentGroup?.id === group.id) {
                    await loadGroup(group.id);
                }

                await loadMyGroups();
            } catch (error) {
                showMessage(error.message, "error");
            } finally {
                removeButton.disabled = members.length <= 1;
            }
        });

        table.appendChild(row);
    }
}

// Retrieve a complete group from the backend.
async function loadGroup(groupId) {
    const version = ++groupRequestVersion;

    const group = await get(`/groups/${groupId}`);

    if (version !== groupRequestVersion) {
        return;
    }

    displayGroup(group);
}

// Hide the currently displayed group.
element("closeGroup").addEventListener("click", () => {
    groupRequestVersion++;

    currentGroup = null;

    element("groupDetails").hidden = true;
    element("memberTableBody").replaceChildren();
    element("memberUserId").value = "";
});

// =========================================
// GROUP CREATION
// =========================================

// Create a new group.
handleForm("createGroupForm", async form => {
    const name = element("groupName").value.trim();

    const creatorUserId = readId("creatorUserId");

    if (!name) {
        throw new Error("Enter a group name.");
    }

    const group = await post("/groups", {
        name: name,
        creatorUserId: creatorUserId
    });

    // Prevent older group requests from overwriting this selection.
    groupRequestVersion++;

    displayGroup(group);

    form.reset();

    fillInput("creatorUserId", creatorUserId);

    showMessage(
        `Group created successfully. Your group ID is ${group.id}.`
    );

    await loadMyGroups();
});

// =========================================
// JOIN GROUP
// =========================================

// Join an existing group.
handleForm("joinGroupForm", async form => {
    const groupId = readId("joinGroupId");
    const userId = readId("joinUserId");

    await post(`/groups/${groupId}/join`, {
        userId: userId
    });

    form.reset();

    fillInput("joinUserId", userId);

    showMessage("Group joined successfully.");

    await loadGroup(groupId);

    await loadMyGroups();
});

// =========================================
// GROUP LOOKUP
// =========================================

// Retrieve a group using its ID.
handleForm("loadGroupForm", async () => {
    const groupId = readId("lookupGroupId");

    await loadGroup(groupId);

    showMessage("Group loaded successfully.");

    element("groupDetails").scrollIntoView({
        behavior: "smooth",
        block: "start"
    });
});

// =========================================
// ADD GROUP MEMBER
// =========================================

// Add a new member to the selected group.
handleForm("addMemberForm", async form => {
    if (!currentGroup) {
        throw new Error("Load a group first.");
    }

    const userId = readId("memberUserId");
    const groupId = currentGroup.id;

    // Prevent duplicate member requests.
    const alreadyMember = (currentGroup.members ?? [])
        .some(member => member?.id === userId);

    if (alreadyMember) {
        throw new Error(
            "This user is already a member of the group."
        );
    }

    await post(`/groups/${groupId}/members`, {
        userId: userId
    });

    form.reset();

    showMessage("Member added successfully.");

    if (currentGroup?.id === groupId) {
        await loadGroup(groupId);
    }

    await loadMyGroups();
});

// =========================================
// PAGE INITIALIZATION
// =========================================

// Restore the previously selected group.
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

// Initialize the groups page.
async function initializeGroups() {
    await Promise.all([
        loadMyGroups(),
        restoreGroup()
    ]);
}

initializeGroups();
