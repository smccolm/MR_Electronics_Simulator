# Home and projects

Start the desktop app to see Home. **New Project** creates a separate file with an empty breadboard and schematic. Give it a unique name and press Enter. **Open Project** browses for an existing file. You can also click the thumbnail of a recent project.

## Find your work

- **Recent Projects** shows up to twelve projects in opening order. On the first run after upgrading, the app looks for existing projects in its project folder, including Lab A. Hover for the file path. The × removes only the shortcut from this list. Open the file again to restore it.
- **Examples** makes an editable copy. Try the 555 and CD4026 counter, then select **Oscilloscope → Live**. The packaged original stays unchanged.
- **Guided Exercises** starts a named project for Lab A, the counter or the 555 blinker. Lab A opens with the green placement plan. Choose **Fit next** or **Apply all**. Press **F5** to measure the board.
- **Settings** shows the project folder. Turn on **Reopen last project on startup** to resume after exiting with a project open. Explicitly closing the project returns you to Home on the next launch.

A thumbnail is a snapshot of the saved board at a fixed angle. It uses the real placement and does not change the saved camera. Large, unavailable or unreadable files can appear without a thumbnail. You can still use Open Project to locate a moved file.

## File menu

| Command | Shortcut | Effect |
|---|---|---|
| New Project | Ctrl+N | Creates a blank project beside the active file. From Home it uses the project folder. |
| Open Project | Ctrl+O | Lists projects near the active file. Browse selects another folder. |
| Open Recent | | Switches to another recently opened project. |
| Close Project | Ctrl+W | Stops the active session, releases the project and goes Home. |
| Save | Ctrl+S | Saves the current project. Accepted edits also save automatically. |
| Save As | Ctrl+Shift+S | Makes an independent copy and switches to it. |
| Project Properties | | Shows the file, identity, revision, board details, records and external changes. |
| Exit | Alt+F4 | Closes the application. |

Save a scope capture before leaving if you want to keep it. When leaving an editor with unsaved firmware or computer code, respond to the draft prompt. See [project ownership](projects.md) and [workbench controls](build.md).

## Vocabulary

A **project** is the saved collection of work in a .mrlab file. One project can contain several **boards**. A **breadboard** is a physical prototyping surface. A **schematic** is the circuit drawing. A **module** is a reusable circuit or assembly. Build describes an action, including compiling firmware. Use **Tools** for the module library, linked boards, generating a board or drawing, and synchronization.

## Desktop behavior and tests

Home stores recent paths and startup preferences in the user's local home.json. It reads the previous last-project.txt preference on migration. The CLI and MCP project operations and file format are unchanged. Explicit --lab-file launches select the named file directly. Closing the desktop project releases its file lock and local automation service. Home previews read snapshots without creating project owners. No AI connection is required.

Run the exported application with --headless -- --offline-test to exercise an isolated profile. The test checks project identity, duplicate names, both close paths, releasing the lock, loading recent projects, startup preferences, Lab A and the counter copy when packaged. Look for HOME_PROJECTS_OK and FRESH_LAUNCH_OK.
