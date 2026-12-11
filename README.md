# ChatRoom Legacy Code Exam: Solution

| | |
| --- | --- |
| **Student** | _&lt;your name&gt;_ |
| **Class** | _&lt;your class&gt;_ |
| **Starter repository** | <https://github.com/Nik-Sun/ChatRoom-Legacy-Code-Exam> |

ChatRoom is an ASP.NET Core MVC application with registration, login, chat rooms,
room membership and messages. This repository contains the starter project
upgraded to **.NET 10 LTS**, refactored into a service layer with asynchronous
database access, covered by automated tests, and extended with room-owner
membership management.

## Requirements

- **.NET SDK 10.0.x** (developed and verified with SDK `10.0.401`)
- SQL Server for running the web app. The default connection string uses
  **SQL Server Express LocalDB** (`(localdb)\mssqllocaldb`), installed with Visual
  Studio's "Data storage and processing" workload or the SQL Server Express installer.
- No database is needed for the tests (they use EF Core InMemory).

## Local database setup

The connection string is in `ChatRoom.WebApp/appsettings.json`:

```json
"DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=ChatRoom;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
```

- At startup the application calls `EnsureCreatedAsync()` once. This creates the `ChatRoom`
  database with the demo data if it does not exist. No migrations are needed.
- To use another SQL Server instance without committing credentials, override the
  connection string with user secrets or an environment variable, for example:

  ```text
  dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<your connection string>" --project ChatRoom.WebApp
  ```

- If you ran the old .NET 6 version before, drop its `ChatRoom` database so the
  schema is recreated by the .NET 10 Identity version
  (`sqllocaldb` / SSMS: `DROP DATABASE ChatRoom`).

Demo accounts (username = password): `guest`, `guest2`, `maria`.

## Build, test and run

From the solution directory:

```text
dotnet restore ChatRoom.sln
dotnet build ChatRoom.sln
dotnet test ChatRoom.sln
dotnet run --project ChatRoom.WebApp
```

The launch profile runs in the `Development` environment and serves
`https://localhost:13369` and `http://localhost:13370`. For HTTPS, trust the
ASP.NET Core development certificate once:

```text
dotnet dev-certs https --trust
```

## Framework upgrade (.NET 6 → .NET 10 LTS)

All five projects now target `net10.0`.

| Package | Before | After |
| --- | --- | --- |
| Microsoft.EntityFrameworkCore | 6.0.11 | 10.0.16 |
| Microsoft.EntityFrameworkCore.SqlServer | 6.0.11 | 10.0.16 (WebApp only; removed from ChatRoom.Data, which never used it) |
| Microsoft.EntityFrameworkCore.InMemory | **7.0.0** (mismatched) | 10.0.16 |
| Microsoft.EntityFrameworkCore.Tools | 6.0.11 | 10.0.16 |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore | 6.0.11 | 10.0.16 |
| Microsoft.AspNetCore.Identity.UI | 6.0.11 | 10.0.16 |
| Microsoft.AspNetCore.Diagnostics.EntityFrameworkCore | 6.0.11 | 10.0.16 |
| Microsoft.NET.Test.Sdk | 17.1.0 | 18.13.0 |
| NUnit | 3.13.3 | 4.6.1 |
| NUnit3TestAdapter | 4.2.1 | 6.4.0 |
| NUnit.Analyzers | 3.3.0 | 4.15.0 |
| coverlet.collector | 3.1.2 | 10.1.1 |
| Moq | 4.18.3 | 4.20.72 |

Removed obsolete or conflicting dependencies:

- `Microsoft.AspNetCore.Identity` **2.2.0**: an old ASP.NET Core 2.2 package that
  conflicts with the shared framework. `PasswordHasher` and the other types now come
  from `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.
- `Microsoft.AspNetCore.Mvc.Razor.RuntimeCompilation`: obsolete in .NET 10 and
  never enabled in `Program.cs`. Its only effect was to make an unused
  `using Microsoft.AspNetCore.Razor.Language.Intermediate;` in `Register.cshtml.cs`
  compile. That `using` was removed.
- `Microsoft.VisualStudio.Web.CodeGeneration.Design`: scaffolding-only package, not
  needed to build or run the app.
- `CopyRefAssembliesToPublishDirectory`: obsolete MSBuild property.

Adapted APIs and configuration:

- The Identity pages' `_ValidationScriptsPartial` pointed at
  `~/Identity/lib/jquery-validation-unobtrusive/jquery.validate.unobtrusive.js`.
  The Identity UI 10 package moved that file under `dist/`, so after the upgrade it
  returned 404 and the Login/Register pages lost client-side validation. The partial
  now uses the application's own copies in `wwwroot/lib`, which also removes the
  dependency on an external CDN.
- `TrustServerCertificate=True` was added to the LocalDB connection string, because
  Microsoft.Data.SqlClient now encrypts connections by default.
- `EnsureCreated()` was moved out of the `ApplicationDbContext` constructor into an
  awaited startup step. It used to run a blocking database call for every request.
- `ApplicationDbContext` now uses a `SeedAwareModelCacheKeyFactory`. EF Core caches
  one model per context type, so seeded and unseeded contexts (`seedDb`) could
  otherwise share the wrong cached model.

## Refactoring

### Service layer (`ChatRoom.Services`)

| Service | Operations |
| --- | --- |
| `IChatService` | `GetChatRoomAsync`, `IsMemberAsync`, `GetChatDetailsAsync`, `SaveChatRoomAsync`, `DeleteChatRoomAsync`, `EditChatRoomAsync` |
| `IHomeService` | `GetUserChatRoomsAsync` |
| `IMessageService` | `SaveMessageAsync` |
| `IUserService` | `GetUsersToAddAsync`, `GetUsersToRemoveAsync`, `AddUserToRoomAsync`, `RemoveUserFromRoomAsync` |

- The view/service models moved from `ChatRoom.WebApp/Models` to
  `ChatRoom.Services/Models/{ChatRoom,Home,Message}` (namespaces
  `ChatRoom.Services.Models.*`). Views no longer receive EF entities: user lists
  use `UserModel` instead of `ChatUser`.
- The services are registered as scoped in `Program.cs`. Controllers depend only on
  service interfaces and no longer use `ApplicationDbContext`. Request handling,
  model validation and HTTP results remain in the controllers, and all existing
  authorization checks are kept.
- All database I/O is asynchronous (`ToListAsync`, `FirstOrDefaultAsync`, `AnyAsync`,
  `FindAsync`, `SaveChangesAsync`) and awaited through services and controller
  actions. There is no `Task.Run`, `.Result` or `.Wait()`.
- Room deletion removes the room's memberships and messages explicitly, so no
  orphaned rows remain. Multi-collection loads use split queries.
- Messages are shown in posting order (previously unordered).

### Security fixes found during review

- **Posting messages:** any logged-in user could post into any room, including rooms
  they are not a member of or that do not exist. The controller and `MessageService`
  now require an existing room and membership.
- **Membership forms:** the room id is posted in a hidden field and can be tampered
  with. Ownership is verified on the server, in the service, for every POST.
- **Antiforgery:** `AutoValidateAntiforgeryTokenAttribute` is applied globally. Every
  MVC form already rendered a token, but the server never validated it.
- The Details page script no longer throws when a room has no messages.

## Room membership management

- **Add User** (owner only) lists users who are not members of the room. Posting
  adds the selected user, with no duplicate memberships. A concurrent duplicate that
  hits the composite key is caught and reported as "already a member".
- **Remove User** (owner only) lists the room's members except the owner, because
  removing the owner would lock them out of their own room. Posting removes the
  selected membership.
- The owner check and the room/user existence checks run in `UserService` and return
  a `MembershipResult`. The controller maps it to a response:
  - success: redirect to the room's Details page with the updated member list
  - room or user not found: 404
  - not the owner: 401
  - already a member, not a member, or removing the owner: redirect back with an
    error message
- A POST with an invalid model (for example a missing room id) returns 400.
- Invalid requests never modify membership data.

## Tests (`ChatRoom.Tests`, NUnit)

Every test inherits `UnitTestsBase` and gets a fresh, isolated `TestDb`
(EF Core InMemory). The suite has 34 tests. Persisted changes are asserted through
a separate `DbContext`, not the context under test. The tests cover:

- room details, lookup, membership, creation, deletion (with cascade) and editing
- a user's rooms
- message creation, plus rejection of non-members, invalid rooms and empty content
- candidate lists for adding and removing users
- successful add and remove, duplicate adds, invalid room or user, removing a
  non-member or the owner, and non-owners trying to manage another user's room
- controllers (`ChatRoomControllerTests`), using the real services and a signed-in
  test user: non-owners get 401 on AddUser/RemoveUser (GET and POST), Edit and
  Delete; a tampered room id is rejected; non-members cannot view a room or post in
  it; success redirects to the updated member list; duplicates redirect back with
  an error; an invalid room or user returns 404

`TestDb` changes: it is created with `await TestDb.CreateAsync()` instead of a
constructor that blocked on `UserManager.CreateAsync(...).Wait()`. Database names
use a GUID instead of `DateTime.Now.Ticks`, which could collide.

## Source

Original teaching material: SoftUni / Software University, Software Engineering
course, Working with Legacy Code exam skeleton (<https://github.com/SoftUni/ChatRoom>).
Third-party license files are retained in `ChatRoom.WebApp/wwwroot/lib`.
