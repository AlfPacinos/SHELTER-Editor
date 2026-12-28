# Project rules for coding agents

This Unity project is S.H.E.L.T.E.R. (Scripted Hex Editor for Laying out Terrain, Encounters and Rooms; Fallout 1 and Fallout 2 map editor plugin).

## Keep the user manual up to date

Every time you add a new feature, or change an editor behavior, a button, a field or a tab, update `USER_MANUAL.md` in the same change. This is a required part of the change, not an optional extra.

1. Add or change the section for the feature in `USER_MANUAL.md`. Use the same names as the buttons, fields and tabs in the Play mode editor (`Assets/OFFalloutEditor/Runtime/FalloutMapPlayEditor*.cs`).
2. If the change adds a new screen, tab or main action, add its name to the `required` list in `FalloutMapSelfTest.TestUserManual` in `Assets/OFFalloutEditor/Editor/FalloutMapSelfTest.cs`. The self test then fails when the manual does not mention the feature.
3. Update `README.md` if the summary, self test coverage or test status changes.
4. Run the batch self test (see `USER_MANUAL.md`, section 16). It must end with `SELF TEST RESULT: ALL PASSED`.
5. Update the in-tool help (`Assets/OFFalloutEditor/Help/HowToUse.md`) and the tooltips (`Assets/OFFalloutEditor/Runtime/UiTips.cs`) for any button, tool or screen you add or change. The self test checks that every tool, tab and line of the Show menu has a tooltip and every screen has a help page.
6. Add every new feature to the in-app Tutorial: a step in a fitting lesson, or a new lesson (`TutorialLessons.cs`, `TutorialLessons.Talks.cs`, `TutorialLessons.Stories.cs`), with **Show me** and, where the editor can see it, automatic detection (`FalloutMapPlayEditor.TutorialLook.cs`). Every step says how it is done: one line on what it is for, then every click in order (`Do(...)`), with the names of buttons between stars. The last line is the one that ends the step. When you add a lesson, update the number of lessons in the README, the manual and the help. Fixes and small settings need no step.

## Keep scripts short

These rules are for new code and for files you change anyway. Do not rewrite old code only for them.

1. **Length.** Aim for at most 300 lines in a script. 400 is the limit. Between 300 and 400 a file is fine when it does one job. Split by topic, never only to reach the number.
2. **Line length.** A new line of code has at most 160 letters. Texts between quotes do not count. Never put more code on a line to make a file shorter.
3. **Own classes.** Put a new feature in a class of its own, as `Stamps` and `LearnCache` are, and test it without the editor window. `FalloutMapPlayEditor` gets only what draws the feature and calls it. A new `FalloutMapPlayEditor.*.cs` file is still the same big class: every field in it is shared with all the others.

The self test (`FalloutMapSelfTest.CodeRules.cs`) checks rules 1 and 2 in every `.cs` file of the project. It knows how many old lines are too long (`OldLongLines`). That number only goes down: lower it when you split old lines, never raise it.

## Write simple English

Write user-facing text, the manual and replies in brief, simple English. Use short sentences and common words.

## Project facts

- Editor sources: `Assets/OFFalloutEditor/Editor/` (asmdef `OFFalloutEditor.Editor`): the self test and GUI test only. The tool itself runs only in Play mode.
- Runtime sources: `Assets/OFFalloutEditor/Runtime/` (asmdef `OFFalloutEditor.Runtime`): shared map/game data code and the Play mode editor (`FalloutMapPlayEditor`). Keep runtime files free of `UnityEditor` APIs.
- No menu and no editor window: press **Play** in any scene; the editor starts automatically in the Game view.
- Do not run Unity batch mode on the open project while the user's Unity editor has it open. Use a temporary project copy for batch tests.
- Fallout 2 game folder for tests: `D:\Games\Fallout 2` (or `OF_FALLOUT_GAME`).
- Fallout 1 game folder for tests: `C:\Program Files (x86)\Steam\steamapps\common\Fallout` (or `OF_FALLOUT1_GAME`). It uses DAT1 archives (`master.dat`, `critter.dat`).
