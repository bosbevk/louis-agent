// The audit record's MongoDB setup, run once by a person as the database's admin before the store's first start, and
// again for each new format. It makes what the store's own user can't: the lines' and the writers' collections of the
// format, the index recovery reads one writer's lines through, and a role and a user that may find and insert lines,
// and find, insert and update writers, and never delete or rewrite a line or make an index.
//
// Run it in the database the store's address names, handing it the format and the store's user; when it makes the
// user, mongosh asks for that user's secret at its prompt, so it is never typed on the command line:
//
//   mongosh "<the admin's address>/louis_agent_audit" --eval "var format='format-4', user='audit_writer'" --file audit-mongo-setup.js
//
// It can run again: what is there is kept, the role is granted its privileges again, and the user is given the role.
// A grant only adds, and it is what both MongoDB and Azure DocumentDB accept, since DocumentDB can't rewrite a role.
// The lines are never sharded: each line's place in the chain is its _id, whose index keeps one line per place only
// on a collection that isn't.

if (typeof format !== 'string' || !/^format-[0-9]+$/.test(format)) {
    throw new Error("Name the format the store writes, such as --eval \"var format='format-4'\"");
}
if (typeof user !== 'string' || user.length === 0) {
    throw new Error("Name the store's user, such as --eval \"var user='audit_writer'\"");
}

const lines = `${format}.lines`;
const writers = `${format}.writers`;
const database = db.getName();

// Both collections are made here, so the store's start check finds them, and its user never needs to make one.
const existing = db.getCollectionNames();
for (const name of [lines, writers]) {
    if (!existing.includes(name)) db.createCollection(name);
}

// One writer's lines in their order, which recovery reads and the store's start check asks for by this name.
db.getCollection(lines).createIndex({ writer: 1, _id: 1 }, { name: 'writer_1__id_1' });

// The role and the user live in admin, the role's privileges scoped to this database's two collections.
const admin = db.getSiblingDB('admin');
const role = `audit_writer_${database}_${format}`;
const privileges = [
    { resource: { db: database, collection: lines }, actions: ['find', 'insert'] },
    { resource: { db: database, collection: writers }, actions: ['find', 'insert', 'update'] },
];
if (admin.getRole(role) === null) admin.createRole({ role, privileges, roles: [] });
else admin.grantPrivilegesToRole(role, privileges);

const grant = [{ role, db: 'admin' }];
if (admin.getUser(user) === null) {
    admin.createUser({ user, pwd: passwordPrompt(), roles: grant });
} else {
    admin.grantRolesToUser(user, grant);
}

print(`Set up ${database}: ${lines} and ${writers}, the index writer_1__id_1, the role ${role} and the user ${user}`);
