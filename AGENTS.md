# Schrodinger delivery

- Keep the repository scoped to tools that run within Rhino.
- Maintain one plug-in identity and one versioned `.yak` release. Each supported runtime can have its own build of `Schrodinger.rhp`, with the same `Schrodinger.rui` and command IDs. Use the `Mspd` toolbar until the toolbox needs more groups.
- Keep the plug-in ID, existing command names, and existing RUI, toolbar, button, and macro identifiers stable so releases can preserve the user's layout. Verify Windows installation, button invocation, and upgrade behavior before claiming host support.
- The Windows preview branch may bundle unverified features for one acceptance session. Its commits and prerelease artifacts are for acceptance. Keep the feature branches and the preview branch separate from `main`.
- For a formal release, branch from the latest `main` and port only the individual feature that passed agreed tests, with its toolbar entry and relevant tests. Merge it through a PR. Leave unaccepted features and their toolbar entries on their branches. Report cloud and Windows Rhino test results separately.
- After that PR merges, bump the shared package and assembly version through the release process, build the formal `.yak` from `main`, and attach it to GitHub Releases. Leave the Rhino public package source untouched.

## Windows Rhino compatibility

- Support Rhino 8, Rhino 9, and subsequent Rhino major versions as they are released. Keep Rhino 8 and Rhino 9 in the compatibility matrix when adding newer versions.
- Set and document the minimum tested service release and .NET runtime for each supported major version. Prefer RhinoCommon APIs available on the oldest supported host. If a newer API is needed, provide a compatible path for the older supported hosts and verify both paths.
- In each supported Rhino major version, verify installation, plug-in load, toolbar and command entry points, the changed feature, and upgrades where applicable. Record the tested Rhino build and runtime. Repeat these checks when a new Rhino major version is released. Treat untested hosts as pending verification.
