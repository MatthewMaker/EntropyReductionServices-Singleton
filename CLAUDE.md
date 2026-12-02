# CLAUDE.md

Working notes for this repository. Conventions here override general defaults.

## What this repo is

A Unity project whose only real content is the embedded package at
`Packages/com.entropyreductionservices.singleton/`. The surrounding project exists so the package
can be opened, compiled and tested by a real editor — it is a test harness, not an application.

The package ships two things: the singleton base class in `Runtime/`, and eleven Roslyn analyzers
that enforce their contract in *consuming* assemblies.

## Branching and releases

**Trunk plus annotated tags.** Work on a short-lived branch off `main`, rebase it onto `main`, and
merge with a merge commit (`--no-ff`); small fixes go directly on `main`. No `develop`, no release
branches. Linear history is deliberately not required, since it would forbid those merge commits.

Release branches are deliberately not used: they exist so a team can stabilise a release while
feature work continues elsewhere, and there is no parallel work here to stabilise against. If a
patch is ever needed for an older minor after `main` has moved past it, cut `release/x.y` from that
tag at that point — lazily, not as routine.

A release is a version bump, a commit, and an annotated tag on `main`.

### Release checklist

`scripts/release.sh` runs every step below in order and refuses to tag if any of them fails:

```sh
scripts/release.sh minor                 # plan + full verification, writes nothing
scripts/release.sh minor --execute       # bump, rebuild, verify, commit, tag (local)
scripts/release.sh 2.3.1 --execute --push
```

`--skip-unity` drops the Unity suites and the editor-installed check, for a machine without Unity.
Use it only when the runtime code matches a commit whose suites you have already run; the tag
message records that they were skipped.

It is a local script rather than a workflow because its Unity suites run on the project's own
editor (6000.6), while CI runs them only on the 6000.3 floor. It refuses to start unless the tree is clean, `main` matches `origin/main`, a
matching Unity editor is installed (unless `--skip-unity`; it asks `unity editors --installed`,
or takes an explicit `UNITY=/path/to/editor`), and `CHANGELOG.md` has an `## [Unreleased]` heading to
promote. Rules still sitting in `AnalyzerReleases.Unshipped.md` are not a blocker — the script
moves them into `AnalyzerReleases.Shipped.md` under the new version as part of the release commit. Pushing is a separate flag: a
local tag is trivially deletable, a pushed one triggers publication.

### Pre-releases

```sh
scripts/release.sh 3.0.0-pre.1 --execute --push
```

A pre-release takes one of the suffixes Unity's package validation accepts — `-pre.N`, `-rc.N` or
`-exp.N`, with N from 1 — and is always given as an explicit version, as is whatever follows it:
`major`/`minor`/`patch` are refused while `package.json` holds a pre-release. It differs from a
release in three places:

- `release.sh` leaves `AnalyzerReleases.Unshipped.md` alone; its rules ship with the release the
  pre-release leads to.
- `release.yml` creates a GitHub *pre-release*, never shown as the latest release, and publishes
  to Verdaccio under the npm dist-tag named by the label (`pre`, `rc`, `exp`), so `latest` stays
  on the last release.
- OpenUPM's `minVersion: 3.0.0` excluded the 3.0.0 pre-releases, since semver sorts them below it.
  The `openupm` job runs on every `v*` tag; what OpenUPM does with a later pre-release is untested.
- The CHANGELOG is append-only, as Unity's own packages keep theirs: one section per pre-release,
  each a delta on the one before, and a published section is never edited. When a later build
  changes or fixes something a pre-release introduced, that goes in as a new entry in the later
  section. The release's GitHub notes roll the sections up: `release.yml` appends every `x.y.z-*`
  section, under its own heading, to the `x.y.z` section.

Consumers see pre-release versions in the Package Manager window only with *Project Settings >
Package Manager > Enable Pre-release Packages* on; a version named explicitly in `manifest.json`
resolves regardless.

`CommittedAnalyzerVersionTests` compares the DLL's informational version, which keeps the suffix:
its assembly version reads `3.0.0.0` for every 3.0.0 pre-release alike.

The manual steps it automates, for reference — steps 2 and 3 are the ones that silently produce
a broken package if skipped:

1. **Update `CHANGELOG.md`** — rename the `[Unreleased]` heading to the new version, or add one.
   Keep a Changelog format; `Changed`/`Fixed`/`Added`, breaking items marked **Breaking:**.
2. **Bump `"version"` in `package.json`, then run `python3 scripts/sync-version.py`** to regenerate
   `Analyzers~/Version.props`. Move any rules in `AnalyzerReleases.Unshipped.md` across under a new
   `## Release x.y.z` heading. `--check` then verifies all four agree (see below).
3. **Rebuild and recommit the analyzer DLL.** The csproj stamps the version into the assembly, so
   a version bump without a rebuild ships a binary claiming the old version. `CommittedAnalyzerVersionTests`
   in `Analyzers~/Tests` fails when you forget.
4. **Verify locally** — all four suites, below. CI covers the 6000.3 floor, not the project's
   editor.
5. **Commit**, then `git tag -a vX.Y.Z -m "..."`, then `git push origin main --follow-tags`.
6. **Publishing is automatic.** Pushing the tag triggers `.github/workflows/release.yml`, which
   signs the package once with `upm pack` and publishes that tarball as a GitHub Release asset, to
   Verdaccio, and (when `OPENUPM_ENABLED` is set) to OpenUPM. Check the workflow result rather than
   assuming — a tag whose version does not match `package.json` is rejected before anything is
   signed. There is no dry run: the `release` environment accepts only `v*` tags, so the first
   run of any change to the workflow is a real release.

   If a pushed tag never starts a run (an Actions outage dropped the event for v4.0.1), start it by
   hand on the tag: `gh workflow run release.yml --ref vX.Y.Z`. The same works to finish a partial
   release. A second run for a tag reuses the published GitHub Release asset rather than signing
   again, so it either fills the gaps with the same bytes or does nothing. This only works for tags
   cut after the trigger was added, since a dispatched run uses the workflow file as of the tag.

   `VERDACCIO_TOKEN` is a JWT from Verdaccio's GitHub OAuth login and expires a year after it is
   issued. The Verdaccio job prints its expiry date, warns within 30 days of it, and fails once it
   has passed. To renew: log in to Verdaccio again, then
   `gh secret set VERDACCIO_TOKEN --env release`.

### The version locations

`package.json` is the source of truth. The others are generated from it or checked against it by
`scripts/sync-version.py`, so they can no longer drift silently:

| File | Field | How it is kept true |
|---|---|---|
| `…/package.json` | `"version"` | **source of truth** — edit this one |
| `…/Analyzers~/Version.props` | `<Version>` | generated; imported by the analyzer and test csproj |
| `…/CHANGELOG.md` | the top `## [x.y.z]` heading | checked |
| `…/Analyzers~/AnalyzerReleases.Shipped.md` | the top `## Release x.y.z` heading | checked |
| `…/Runtime/Analyzers/ERS.Singleton.Analyzers.dll` | stamped assembly version | checked by `CommittedAnalyzerVersionTests` |

```sh
python3 scripts/sync-version.py            # regenerate Version.props
python3 scripts/sync-version.py --check     # exit 1 if anything disagrees
```

`--check` runs in the CI analyzer job and in `.githooks/pre-commit`, beside the severity check.

Semver against *consumers*. Raising `"unity"` (the minimum editor) drops support for a class of
consumers and is a major bump — that is why 2.0.0 followed 1.0.2.

## Verifying before a release

The Unity job in `ci.yml` runs both suites on 6000.3.24f1, the floor. It activates a Personal
licence from the `UNITY_EMAIL` and `UNITY_PASSWORD` secrets: `UNITY_LICENSE` holds a `.ulf` whose
machine binding never matches a runner, so GameCI falls back to the account, and returns the
licence when the job ends. **Treat a local run as the gate** for the project's own editor, which CI
does not cover.

Note for zsh: paths containing `Analyzers~` must be quoted or the tilde is expanded and the `cd`
fails.

```sh
# Run from the repo root. Each step is a subshell, so the cd does not carry into the next.
PKG="Packages/com.entropyreductionservices.singleton"
# The installed editor matching ProjectVersion.txt, found the way release.sh finds it (macOS path).
VER="$(awk -F': ' '/^m_EditorVersion:/ {print $2}' ProjectSettings/ProjectVersion.txt)"
UNITY="$(unity editors --installed --json --verbose --no-banner \
  | jq -r --arg v "$VER" '.data[] | select(.version == $v) | .location')/Contents/MacOS/Unity"

# 1. Analyzer builds clean. TreatWarningsAsErrors catches RS-prefixed authoring mistakes
#    (unregistered rules, missing release tracking) that would otherwise ship silently.
( cd "$PKG/Analyzers~" && dotnet build -c Release -p:TreatWarningsAsErrors=true )

# 2. Rules actually fire. The analyzer resolves its base type by metadata name and registers no
#    actions when that lookup misses, so "it built" says nothing about whether any rule works.
( cd "$PKG/Analyzers~/Tests" && dotnet test -c Release )

# 3. The committed DLL matches its source, checked behaviourally rather than by bytes.
#    --no-incremental is required: an up-to-date build recompiles nothing, so the analyzer emits
#    no warnings and the check reports zero rules firing, which looks exactly like total failure.
#    Count unique ids, not lines — each warning is printed twice.
cp "$PKG/Analyzers~/bin/Release/ERS.Singleton.Analyzers.dll" "$PKG/Runtime/Analyzers/"
( cd "$PKG/Analyzers~/StalenessProbe" && dotnet build -c Release --no-incremental 2>&1 \
    | grep -oE "(warning|error) ERS[0-9]{4}" | sort -u )   # expect every id --list-ids prints

# CI drives the same loop from .editorconfig rather than a hardcoded list:
#   python3 scripts/sync-analyzer-severities.py --list-ids

# 4. Runtime behaviour, both platforms. Unity needs Assets/ and ProjectSettings/ present.
"$UNITY" -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode \
  -testResults /tmp/edit.xml -logFile /tmp/edit.log
"$UNITY" -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform PlayMode \
  -testResults /tmp/play.xml -logFile /tmp/play.log
```

Batchmode exits non-zero on failure; read the `<test-run>` attributes in the XML for counts.

## Analyzer severities

`.editorconfig` at the repo root is the source of truth. The two `Default.ruleset` files under
`Packages/.../Tests/` are **generated** from it:

```sh
python3 scripts/sync-analyzer-severities.py            # regenerate after editing .editorconfig
python3 scripts/sync-analyzer-severities.py --check     # exit 1 if drifted
python3 scripts/sync-analyzer-severities.py --list-ids  # every rule id, one per line
```

`--list-ids` is what the staleness-probe CI step loops over, so a rule added to `.editorconfig` is
checked against the committed DLL without anyone editing the workflow.

Both formats are required and neither is redundant: IDEs read `.editorconfig`, while Unity ignores
it when running analyzers through the Editor and reads the ruleset instead. Configure one and the
Console and the IDE quietly disagree about severities.

`--check` runs in the CI analyzer job and in `.githooks/pre-commit`. Enable the hook once per
clone — git does not version `.git/hooks`:

```sh
git config core.hooksPath .githooks
```

## Repository settings

The repo is public. These are configured on GitHub rather than in files, except the rulesets, whose
definitions are committed under `.github/rulesets/` as a record:

- **Rulesets.** `release-tags-creation.json`: only repository admins may create a `v*` tag, since
  pushing one triggers publication. `release-tags-immutable.json`: no one, admins included, may
  move or delete a `v*` tag; to do so deliberately, set that ruleset to `disabled`, act, and
  re-enable it. `main-branch.json`: no one may force-push or delete `main`; pull requests are not
  required, so trunk pushes still work. The two tag rulesets match `refs/tags/v*`, the same pattern
  `release.yml` triggers on — change them together.
- **`release` environment.** Deployable only from tags matching `v*`. Holds the secrets
  `UPM_SERVICE_ACCOUNT_KEY_ID`, `UPM_SERVICE_ACCOUNT_KEY_SECRET` and `VERDACCIO_TOKEN`. The
  rulesets control who can create a release tag; the environment controls which refs receive the
  secrets.
- **Immutable releases**, so a published release's tag and assets cannot be changed.
- **Security:** secret scanning with push protection, Dependabot alerts, and private vulnerability
  reporting, which `SECURITY.md` points reporters to.
- **Actions:** every action must be pinned to a full-length commit SHA, and workflows on pull
  requests from all external contributors need approval. The default `GITHUB_TOKEN` is read-only.

**OpenUPM.** Registered through [openupm/openupm#6996](https://github.com/openupm/openupm/pull/6996),
merged 2026-09-27, as `data/packages/com.entropyreductionservices.singleton.yml`: `trackingMode:
githubRelease` with no asset name (every release carries exactly one `.tgz`, which OpenUPM publishes
as-is, signature included), `minVersion: 3.0.0`, `readme: main:README.md`, topic `utilities`. So 2.x
and the 3.0.0 pre-releases stay on GitHub Releases and Verdaccio only. (No tag before 2.6.0 has a
signed Release asset anyway: 2.5.0 was signed, but `upm pack` stamped it with a pre-rewrite commit
that is not in this repository, so it was not backfilled.) To change any of these, open a PR
against that file.

3.0.0, released 2026-09-27, is the first version on OpenUPM. `OPENUPM_ENABLED` has been `true` since
then and stays on: on each tag the `openupm` job asks OpenUPM to publish it and waits for the
result, so check that job like the others.

## Non-obvious repo facts

- **The analyzer's stub Unity hierarchy lives in one place.** `Analyzers~/Shared/SingletonStubs.cs`
  is compiled into `StalenessProbe` and embedded as a resource into the analyzer tests, which
  prepend it to every snippet. Both used to carry their own copy with a comment asking the next
  reader to keep them in step; if the probe modelled a smaller hierarchy than the tests, a rule
  that only misbehaved on one flavour's base passed the committed-DLL check.
- **`Analyzers~` and `Documentation~` end in `~`, so Unity never imports them.** The analyzer
  *source* is therefore invisible to the editor; only the built DLL at
  `Runtime/Analyzers/ERS.Singleton.Analyzers.dll` is. That DLL is committed on purpose, and
  `Analyzers~/StalenessProbe/` is what stops it drifting from its source.
- **The analyzer applies to every assembly referencing the package**, which is Unity's documented
  behaviour for an analyzer under a folder containing an `.asmdef`. That is why the DLL sits beside
  the runtime asmdef and not at the package root. Consumers need no setup.
- **The contract is `Documentation~/contract.md`**, not a source header. It was moved there after
  drifting three times in one day; keep it updated in the same commit as any behaviour change.
- **Test probes are one type per test.** The singleton cache is a static on the closed generic
  type and the whole run shares one domain, so two tests sharing a probe type see each other's
  state. EditMode probes need `[ExecuteAlways]` for `Awake`/`OnDestroy` to run outside play mode.
- **Teardown windows are hard to simulate from a test.** `SingletonRuntime.IsQuitting` is driven by
  `Application.quitting` and has no public setter. The EditMode suite can raise it through the
  internal `SingletonRuntime.OnQuitting()` and clear it through
  `SingletonPlayModeExit.OnPlayModeStateChanged(EnteredEditMode)`, and must always clear it in
  teardown, because the whole run shares one domain. The scene-unload window is a frame stamp that opens
  only while the active scene is unloading, and a test resuming after a load or unload is already
  on a later frame. Assert from inside a probe's own `OnDestroy` instead — see
  `Tests/PlayMode/SceneChangeTests.cs`. Only a single-mode load opens that window, so those tests
  load real scenes, built into `Assets/Scenes/SingletonTests/` by
  `Assets/Editor/SingletonTestFixtureBuilder.cs` and skipped when absent.
- **Distribution is one signed tarball.** `release.yml` runs `upm pack` in the package folder and
  publishes that file to GitHub Releases, Verdaccio and OpenUPM; nothing downstream repacks it.
  `upm pack` follows `.npmignore` and adds only `.attestation.p7m`, the signature — the workflow
  checks that on every release. So that folder's `.npmignore` decides what consumers receive — currently
  everything except `Analyzers~/`, whose only consumer-relevant output is the committed DLL under
  `Runtime/`. Verify a change to it with `npm pack --dry-run` from the package folder. Unity needs
  a `.meta` beside every shipped asset, which is why the ignore file is a deny list rather than a
  `package.json` `"files"` allow list.
- **Two `Default.ruleset` copies exist on purpose.** Unity resolves rulesets per asmdef folder,
  and the single shareable `Default.ruleset` must sit in an `Assets` root that a UPM package does
  not have. They are generated rather than hand-synced — see Analyzer severities above.
- **Three workflows.** `analyzer.yml` runs on pushes to `main`, `v*` tags, pull requests and manual
  dispatch. `release.yml` runs on `v*` tags, and by hand on one (`--ref vX.Y.Z`). `ci.yml` (the Unity job) runs on pushes to `main`,
  tags and manual dispatch. OpenUPM is gated by the `OPENUPM_ENABLED` repository variable rather
  than a disabled workflow; it has been on since 3.0.0, the first version OpenUPM built.
  `.github/dependabot.yml` opens a weekly grouped PR moving the SHA-pinned actions forward.
- **`ci.yml` holds the Unity job despite the name.** It was kept at that path while disabled,
  because GitHub keys a workflow and its disabled state to the file path. Its job skips pull
  requests because it pulls a ~5 GB editor image — a poor trade on every pull request. It first
  deletes unused preinstalled toolchains, because that image exhausted the runner's disk, and uses
  the `base` editor image rather than `il2cpp`. It targets one version, 6000.3.24f1, matching the
  `package.json` floor. Its first run found that the runtime did not compile on that floor.
- **`analyzer.yml`** needs no Unity and is fast, so it is the CI signal on every pull request.
