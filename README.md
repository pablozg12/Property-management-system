# Property-management-system

### Clean and build
- dotnet clean
- dotnet build

### Run the project
- dotnet run

### Create the DATABASE
- dotnet ef database update

Run it again after pulling new migrations. The email index fails if there are users with a repeated email: fix those first.

### First administrator
Every page requires a login. Before the first run, set `ADMIN_EMAIL` and `ADMIN_PASSWORD` in `.env`: the
administrator is created on startup if there is none yet. Remove `ADMIN_PASSWORD` from `.env` afterwards.
Old plain text passwords are hashed on startup and keep working.
