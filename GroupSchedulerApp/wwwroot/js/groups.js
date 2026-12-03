// Group creation and membership management.

import {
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

let currentGroup = null;

// Automatically populate known IDs.
fillInput("creatorUserId", getUserId());
fillInput("joinUserId", getUserId());
fillInput("lookupGroupId", getGroupId());

// Display a group's information and members.
function displayGroup(group) {
    currentGroup = group;

    setGroupId(group.id);

    element("selectedGroupName").textContent = group.name;
    element("selectedGroupId").textContent = group.id;
    element("lookupGroupId").value = group.id;

    element("groupDetails").hidden = false;

    const table = element("memberTableBody");

    table.replaceChildren();

    const members = (group.members ?? []).filter(Boolean);

    for (const member of members) {
        const template = element("memberRowTemplate");

        const row = template.content.cloneNode(true);

        row.querySelector(".member-id").textContent = member.id;
        row.querySelector(".member-name").textContent = member.name;
        row.querySelector(".member-email").textContent = member.email;

        const removeButton = row.querySelector(".remove-member");

        // The backend does not allow removing the last member.
        removeButton.disabled = members.length <= 1;

        removeButton.addEventListener("click", async () => {
            const confirmed = confirm(
                `Remove ${member.name} from ${group.name}?`
            );

            if (!confirmed) {
                return;
            }

            removeButton.disabled = true;

            try {
                await remove(
                    `/groups/${group.id}/members/${member.id}`
                );

                await loadGroup(group.id);

                showMessage("Member removed successfully.");
            } catch (error) {
                showMessage(error.message, "error");
            } finally {
                removeButton.disabled = members.length <= 1;
            }
        });

        table.appendChild(row);
    }
}

// Retrieve a group from the backend.
async function loadGroup(groupId) {
    const group = await get(`/groups/${groupId}`);

    displayGroup(group);
}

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

    displayGroup(group);

    form.reset();

    fillInput("creatorUserId", creatorUserId);

    showMessage(
        `Group created successfully. Your group ID is ${group.id}.`
    );
});

// Join an existing group.
handleForm("joinGroupForm", async form => {
    const groupId = readId("joinGroupId");
    const userId = readId("joinUserId");

    await post(`/groups/${groupId}/join`, {
        userId: userId
    });

    await loadGroup(groupId);

    form.reset();

    fillInput("joinUserId", userId);

    showMessage("You joined the group successfully.");
});

// Look up an existing group.
handleForm("loadGroupForm", async () => {
    const groupId = readId("lookupGroupId");

    await loadGroup(groupId);

    showMessage("Group loaded successfully.");
});

// Add a member to the selected group.
handleForm("addMemberForm", async form => {
    if (!currentGroup) {
        throw new Error("Load a group first.");
    }

    const userId = readId("memberUserId");
    const groupId = currentGroup.id;

    await post(`/groups/${groupId}/members`, {
        userId: userId
    });

    await loadGroup(groupId);

    form.reset();

    showMessage("Member added successfully.");
});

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

restoreGroup();