# Rhino-Mspd development and delivery

- Keep this repository scoped to tools that run within Rhino.
- Maintain one Rhino-Mspd toolbox plug-in. A single `Rhino-Mspd.rhp` registers the commands and a same-name `Rhino-Mspd.rui` defines the toolbars and buttons. Ship them together as one `.yak`. Start with the `Mspd` toolbar and add groups as the toolbox grows.
- Start new work on a separate branch based on the latest `main`. Implement and verify the change on its branch and merge through a pull request. Keep development commits off `main`.
- Keep the toolbox plug-in ID, existing command names, and existing toolbar, button, and macro identifiers stable across upgrades.
- Complete acceptance in Windows Rhino for the current feature before starting the next. Report cloud compilation and automated tests independently from acceptance in the Windows host.
- First accept LocalAssemblyClearance on Windows. Then create a dedicated integration branch from `main` and add the verified command as the first `Mspd` button, keeping the English command name `LocalAssemblyClearance`. Document how to disable the old standalone plug-in and avoid duplicate registrations.
- Before the first toolbox release, test installation and button invocation in Windows Rhino. Test upgrading with an existing layout: old buttons still run, a newly added button appears, and the user's layout is preserved. Keep the fixture package used for the upgrade test separate from the production release.
- After a feature PR merges, increment the shared release version through a release PR. Build the versioned `.yak` from `main` after that PR merges, and attach it to GitHub Releases. Keep releases off the public Rhino package source for now.
- Deliver the branch or PR, an installable package link, install and update steps, and observed test results for each feature. Complete the first toolbox release before integrating RailTweenCurves, then integrate QuickCPlane. Stop after the third feature.
