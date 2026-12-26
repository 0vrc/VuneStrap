# Contributing to VuneStrap

Open an issue before you start on something large, so nobody does the same work twice. Small fixes can go straight to a pull request.

## Make a change

1. Read [docs/architecture.md](docs/architecture.md) to find the right place.
2. Create a branch and make the change.
3. Run `dotnet build VuneStrap.sln` and `dotnet test VuneStrap.sln`.
4. If you changed how something looks, look at it in both themes. [docs/testing.md](docs/testing.md) shows how to save screenshots.
5. Add a line to [CHANGELOG.md](CHANGELOG.md) if users will notice the change.
6. Open a pull request that says what changed, why, and how you tested it.

## Take over a change from Corestrap

VuneStrap is a fork of [Corestrap](https://github.com/selvoxel/corestrap). Add it once with `git remote add upstream https://github.com/selvoxel/corestrap.git`. Then run `git fetch upstream` and `git cherry-pick -x <commit>`, and expect conflicts where VuneStrap or Fishstrap changed the same code.

## Rules

- Never run `Tests/installer.ps1` on a PC that you use. It installs and uninstalls VuneStrap and edits the Roblox links in the registry. GitHub Actions runs it on a machine that is thrown away afterwards.
- Never write to another bootstrapper's folder or registry entries, except to give Roblox links back.
- Put text that users see in `Bloxstrap/Resources/Strings.resx`, in English. The translations come from Bloxstrap and Fishstrap, so don't edit the other `.resx` files by hand.
- Every setting on a page is an `OptionControl` or a `ui:CardAction`, because the search only finds those.
- Use the colours and text styles from `Bloxstrap/UI/Style`, not fixed values.
- Keep copyright and licence notices. If you add a library or code from another project, name it in the pull request, add it to the Licenses page, and put its licence text in `THIRD-PARTY-NOTICES.txt`. That file is part of the exe.
- Don't copy code or pictures from GPL projects, such as Voidstrap. VuneStrap has the MIT licence, so they can't go in.

## Bugs that also exist in Fishstrap

VuneStrap shares most of its launch code with Fishstrap. If a bug exists there too, a fix [in Fishstrap](https://github.com/fishstrap/fishstrap) helps more people. Follow that project's own rules when you contribute there.
