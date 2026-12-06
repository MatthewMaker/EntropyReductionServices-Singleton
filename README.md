# Unity Singletons

[![Analyzer](https://github.com/MatthewMaker/EntropyReductionServices-Singleton/actions/workflows/analyzer.yml/badge.svg?branch=main)](https://github.com/MatthewMaker/EntropyReductionServices-Singleton/actions/workflows/analyzer.yml)
[![Unity 6000.3 tests](https://github.com/MatthewMaker/EntropyReductionServices-Singleton/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/MatthewMaker/EntropyReductionServices-Singleton/actions/workflows/ci.yml)
[![Unity 6000.3+](https://img.shields.io/badge/Unity-6000.3%2B-black?logo=unity)](Packages/com.entropyreductionservices.singleton/package.json)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](Packages/com.entropyreductionservices.singleton/LICENSE)

MonoBehaviour singleton base class that survives domain reload, scene loads and application
shutdown.

The usual Unity singleton is a static field and an `Awake`. That holds until you disable Domain
Reload and your statics outlive the play session, or the app quits and a lazy accessor resurrects
the singleton into a scene that is already unloading, or you mark a nested object
`DontDestroyOnLoad` and Unity quietly ignores you. This package handles all three, states exactly
what it guarantees, and ships analyzers that check callers hold up their end.

MIT licensed. Unity 6.3 LTS and newer.

```csharp
using System;
using System.Collections;
using EntropyReductionServices.Singletons;
using UnityEngine;

public class Timers : MonoBehaviourSingleton<Timers>
{
    public Coroutine After(float seconds, Action callback) => StartCoroutine(Run(seconds, callback));

    public void Cancel(Coroutine timer)
    {
        if (timer != null) StopCoroutine(timer);
    }

    private static IEnumerator Run(float seconds, Action callback)
    {
        yield return new WaitForSecondsRealtime(seconds);
        callback();
    }
}
```

```csharp
private Coroutine _respawn;

private void Start() => _respawn = Timers.Instance.After(2f, Respawn);   // created on first use

private void OnDestroy()
{
    // During teardown Instance hands back the destroyed component rather than null. StopCoroutine
    // reaches its native object, so guard the call; your own managed members need no guard.
    if (Timers.TryGetInstance(out var timers)) timers.Cancel(_respawn);
}
```

To extend `Awake` or `OnDestroy`, override them and call `base.Awake()` first and
`base.OnDestroy()` last: the base methods claim and release the slot. ERS0001, ERS0005 and
ERS0007 check this.

## The contract

> Outside teardown, `Instance` hands back a live singleton or throws — it never returns null.
> During teardown it hands back the destroyed component rather than creating a replacement.

Not recreating is not negotiable — recreating a singleton during teardown leaks objects into an
unloading scene and, on device, can touch XR or audio subsystems that have already shut down. The
destroyed component is a live C# object, so managed calls on it are safe, but anything touching
its GameObject throws. So teardown code asks first, via `IsAvailable` or `TryGetInstance` — not
`?.`, which tests the reference rather than Unity's `==` overload and so is not a guard here.
Everywhere else, dereference directly.

Anything other than teardown that leaves `Instance` unresolvable throws `MissingSingletonException`
naming the type and the reason, so a configuration mistake fails where you made it rather than as
a `NullReferenceException` in unrelated code forty frames later.

## One class, two policies

`MonoBehaviourSingleton<T>` resolves on demand — scene search, then `Resources`, then a bare
GameObject — claims the slot in `Awake`, destroys later duplicates, and lives until the application
quits. That suits stateless services whose existence is an implementation detail. Two attributes
adjust it:

- `[SingletonLifetime(SingletonLifetimePolicy.Scene)]` — die with the scene, for per-scene objects
  such as a level director.
- `[SingletonCreation(SingletonCreationPolicy.FindOnly)]` — resolve from the scene only, and throw
  if nothing was authored rather than conjuring a stand-in, for objects carrying inspector state
  or scene references.

**[Read the full documentation →](Packages/com.entropyreductionservices.singleton/Documentation~/singletons.md)**
for choosing a lifetime and creation policy, the lifecycle walkthrough, edit-mode behaviour, configuration
attributes, and the things this deliberately will not do.

**[contract.md](Packages/com.entropyreductionservices.singleton/Documentation~/contract.md)** is
the normative contract: guarantees, teardown semantics, constraints on your subclass, forbidden
usages, side effects and known gaps. Read it before relying on any of them.

**[CHANGELOG.md](Packages/com.entropyreductionservices.singleton/CHANGELOG.md)** lists what changed in each release.

## Install

### OpenUPM

Published on OpenUPM from 3.0.0; earlier versions are not there.

```zsh
openupm add com.entropyreductionservices.singleton
```

Or add the scoped registry to `Packages/manifest.json` directly:

```json
{
  "scopedRegistries": [
    {
      "name": "package.openupm.com",
      "url": "https://package.openupm.com",
      "scopes": ["com.entropyreductionservices"]
    }
  ],
  "dependencies": {
    "com.entropyreductionservices.singleton": "3.0.0"
  }
}
```

### Tarball

Every release from 2.6.0 attaches a signed `.tgz` to its GitHub Release. Drop it in or beside
your project and reference it by relative path:

```json
"com.entropyreductionservices.singleton": "file:../Packages/com.entropyreductionservices.singleton-3.0.0.tgz"
```

Both routes give a versioned, resolvable dependency that upgrades and rolls back cleanly.

## Analyzers

Twelve Roslyn rules ship with the package and apply to your assembly automatically once it
references `EntropyReductionServices.Singletons` — no asset labels, no manifest entries, nothing
copied into your `Assets` folder. They catch the contract violations that are statically
checkable: a missing or misplaced `base.Awake()`, caching `Instance` in a field, unguarded teardown
access, `?.` on `Instance`, access during `MonoBehaviour` construction or a serialization
callback, `Awake` declared without `override`, `hideFlags` set on a singleton, a type argument
that is not the type itself, `Instance` compared to null, and reflection into the package's
internals.

All twelve ship as warnings, because they arrive with your first reference to the package rather
than by opt-in and should not break a build you did not ask to have linted. Escalating them in
your own project is a three-line `Default.ruleset`. See
[analyzers.md](Packages/com.entropyreductionservices.singleton/Documentation~/analyzers.md).

## Non-goals

Deliberately out of scope. Issues requesting these will be closed with a pointer back here:

- **Dependency injection or a service locator.** Use [VContainer](https://github.com/hadashiA/VContainer)
  or [Reflex](https://github.com/gustavopsantos/Reflex). A half-built registry alongside a real
  container is worse than either alone.
- **Initialization order beyond what references imply.** Lazy resolution already builds a
  dependency before its first user. It cannot order side effects that no reference expresses,
  break a cycle between two `Awake`s, or warm singletons up at a moment you choose. For those,
  touch the `Instance`s you need from an explicit bootstrapper.
- **ScriptableObject config singletons.** A different correctness problem, chiefly that in the
  editor `Instance` *is* the asset and runtime mutation writes to disk. Planned as a separate
  assembly with its own contract rather than bolted onto this one.
- **A general-purpose `Singleton<T>`.** The type name is the one most likely to already exist in
  your codebase or another package. Every type here is prefixed deliberately.

## Compatibility

Unity 6.3 LTS (6000.3) and newer. 6.3 is the floor because it is the oldest Unity still under
support once 6.0 LTS ends in October 2026; 2022 LTS ended in May 2025. Older editors are likely to
work, since nothing here uses an API newer than 2021.3, but they are not tested and so are not
claimed.

CI runs the EditMode and PlayMode suites on the floor, 6000.3.24f1, on every push to `main` and
every tag. Each release is also gated by a local run on the project's own editor (6000.6).

The analyzer targets `netstandard2.0` against Microsoft.CodeAnalysis.CSharp 3.8. Unity 6
documentation specifies Roslyn 4.3, but an analyzer built against older Roslyn loads on newer
hosts, and building against 3.8 keeps it loadable on editors older than the supported floor.

## Developing

The repository is a Unity project with the package embedded at
`Packages/com.entropyreductionservices.singleton/`, so you can open the root folder in Unity and
iterate directly. Analyzer sources live in `Analyzers~/` — the trailing tilde keeps Unity from
importing and trying to compile files that reference Roslyn.

```zsh
brew install --cask dotnet-sdk
cd Packages/com.entropyreductionservices.singleton/Analyzers~
dotnet build -c Release
cp bin/Release/ERS.Singleton.Analyzers.dll ../Runtime/Analyzers/
```

Run the rule tests with `dotnet test` from `Analyzers~/Tests`. CI builds the analyzer, runs
those tests, and separately compiles a deliberately violating file against the *committed* DLL
so a binary that was never rebuilt fails the build.
