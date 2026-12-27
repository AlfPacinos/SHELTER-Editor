# Total-Conversion Project Workflow

## Goal

Let "Start a new project..." create a separate game folder for a total conversion.
The project reads assets from more than one source folder.
Quests and dialogues are never imported from sources.
Repeated sprites are kept only once.

## User workflow

1. Click "Start a new project..." on the start screen.
2. Enter a project name.
3. Choose the folder where the project is created.
4. Add one or more source game folders. Each must contain `master.dat`.
5. Put the sources in priority order. Use **Up** and **Down**.
   The first source has the highest priority.
6. Click "Create project".
   The editor makes the project folder and opens it.
7. Click "Open project..." to open an existing project.
   Recent projects are listed on the project screen.

## Project screen

- **New project**: project name, parent folder, source folders, Up, Down, Remove, Create project.
- **Open project**: choose a project folder and open it.
- **Recent projects**: open a recent project with one click.
- The screen says that quest and dialogue files are read only from the project folder.
  Other files come from the sources in priority order.

## Multi-folder rules

- Sources are ordered by the user.
- The first source has the highest priority.
- If two sources provide the same file, the first source wins.
- If two sources provide the same sprite, only the first one is kept.
- Missing files in a high-priority source fall through to the next source.
- Quests and dialogues are read from the project folder only.
- Source folders are never written to.

## Project file

The project folder holds `project.sources`:

- `name=`: project name
- `source=`: one source folder per line, in priority order

## Loading behavior

- The editor opens the project folder for saving.
- The editor reads assets from all source folders in priority order.
- The editor writes new and changed files only into the project folder.
- Quests and dialogues are read from the project folder only.
- Source folders are never written to.

## Deduplication

- Sprites are identified by file name and size.
- If a sprite already exists, the later copy is skipped.
- The first source's copy is used.

## Open and switch

- "Open project..." loads the project file and its sources.
- Recent projects can be opened from the project screen.
- Switching projects reloads assets from the new source list.

## Limits

- No automatic copying of DAT archives into loose files.
- No merging of maps from several sources into one map.
- No conversion between Fallout 1 and Fallout 2 formats.