# Schrodinger delivery

- Keep the repository scoped to tools that run within Rhino.
- Maintain one `Schrodinger.rhp`, one same-name `Schrodinger.rui`, and one versioned `.yak` release. Use the `Mspd` toolbar until the toolbox needs more groups.
- Keep the plug-in ID, existing command names, and existing RUI, toolbar, button, and macro identifiers stable so releases can preserve the user's layout. Verify Windows installation, button invocation, and upgrade behavior before claiming host support.
- The Windows preview branch may bundle unverified features for one acceptance session. Its commits and prerelease artifacts are for acceptance. Keep the feature branches and the preview branch separate from `main`.
- For a formal release, branch from the latest `main` and port only the individual feature that passed agreed tests, with its toolbar entry and relevant tests. Merge it through a PR. Leave unaccepted features and their toolbar entries on their branches. Report cloud and Windows Rhino test results separately.
- After that PR merges, bump the shared package and assembly version through the release process, build the formal `.yak` from `main`, and attach it to GitHub Releases. Leave the Rhino public package source untouched.
