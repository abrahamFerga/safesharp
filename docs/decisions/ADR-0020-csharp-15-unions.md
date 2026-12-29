# ADR-0020: C# 15 unions and the move to .NET 11

Status: proposed on 2026-12-21. Accepted on 2026-12-23, except section 5: the owner gave the go-ahead to move the pin ("Do it!"), which settles decisions 1 to 3, and [ADR-0029](ADR-0029-decisions-and-direction.md) took decisions 4 to 10 ("Taken on 2026-12-23"). Step 3, the move without unions, was carried out the same day, on the branch `claude/adr20-step3-pin-move-10llk0` (WP-01 in docs/DIRECTION.md). It took decisions 5 and 6 as proposed before ADR-0029 confirmed them, and it moved the pin before decision 7, against the order of work; "Step 3 as carried out" says how far its gate got. Decision 7 is WP-02. Phase 1, unions themselves, is not started. The text above "Step 3 as carried out" was written before the move; where it says "today", it means SDK 10.0.401. The move changes the language contract of [ADR-0002](ADR-0002-toolchain.md) from C# 12 to C# 15 and the SDK pin. It extends [ADR-0012](ADR-0012-structs-and-classes.md), [ADR-0013](ADR-0013-generics.md) and [ADR-0014](ADR-0014-nullable-owners.md), and it touches M7 of docs/04 and the tools of [ADR-0015](ADR-0015-linux-x64-target.md).

## Context
On 2026-12-21 the owner said: "Our C# version should be using Native union types arrived in C# 15 (with .NET 11)".

Today:
- The SDK is 10.0.401 (`global.json`). Its `csc` is 5.9.0-1.26423.113 and knows C# 14 at most. The frontend uses the Roslyn package 5.9.0, the same version (ADR-0002).
- Application sources are C# 12 and bind against the reference assemblies of `net10.0`. The compiler's own code is C# 14 (`Directory.Build.props`).
- LLVM `opt` and `llc` 19.1.0 come from the Mono AOT cross-compiler packs 10.0.12. On Windows they come from the Android workload packs in `C:\Program Files\dotnet\packs`. On Linux, `tools/linux/bootstrap.sh` gets them from NuGet (ADR-0015).
- docs/01 §3 prefers a supported stable LTS SDK and forbids floating `latest` or `preview` settings. docs/04 accepts only features that work with Native AOT. M7 plans `Option<T>` and `Result<T, E>` under names of their own. docs/01 §6 lists "closed sum representations in C#" as a future idea and defers pattern matching.

### Why the tests compile with `/langversion:12`
ADR-0002 chose C# 12 because docs/01 §3 proposed "C# 12 or later stable version recorded in ADR". SDK 10.0.401 could compile C# 14; the choice was not a technical limit. The version defines "valid C#" in the contract accepted(SafeSharp) ⊆ valid(C# at the pinned version + reference SDK) of docs/01 §1. Four places must agree, and they do:
- `RoslynFrontend.SourceLanguageVersion = LanguageVersion.CSharp12`, used for the parse options.
- The managed oracle in `tests/SafeSharp.IntegrationTests/Harness.cs`: `csc /langversion:12` against `packs/Microsoft.NETCore.App.Ref/<RuntimeVersion>/ref/net10.0`.
- The projects that `GateTests` builds with `dotnet build`: `<LangVersion>12.0</LangVersion>`, `net10.0`.
- `"sourceLanguageVersion": "12.0"` in `docs/toolchain-lock.json`.

A fifth place does not agree: `tests/SafeSharp.Benchmarks` compiles the managed side of its programs with the default version of the Roslyn package (C# 14 today), against the assemblies of the runtime it runs on, and loads them into its own process.

What this means:
- Syntax of C# 13 or 14 is an error of the official compiler before any check of SafeSharp runs. `FrontendTests.Uses_the_pinned_language_version` expects CS9202 for `params ReadOnlySpan<int>`, so that a newer Roslyn package cannot widen the language by itself.
- Every accepted program is bound by the rules of C# 12. Later versions also bind some old syntax differently, for example the contextual keyword `field` in property accessors (C# 14) and the span conversions of C# 14 in overload resolution.
- A `union` declaration is not even parsed as one at C# 12 (measured below).

### What C# 15 unions are
All sources were read on 2026-12-21. S1 to S6, S8, S9 and S13 to S16 were read directly. The others were read through an automated page reader, and they contribute only short version strings and states, which must be read again before the pin moves.

| Question | Answer | Sources |
| --- | --- | --- |
| Released? | Yes. .NET 11.0.0 shipped on 2026-11-10 with SDK 11.0.100. 11.0.1 with SDK 11.0.101 followed on 2026-12-08. Both SDKs report C# 15.0. .NET 11 is an STS release, supported until 2028-11-14, the same day as the LTS release .NET 10. | S6, S7, S12 |
| Stable or preview? | Stable. RC 1 (2026-09-08) stabilized unions and made C# 15 the default for `net11.0`; unions no longer need `<LangVersion>preview</LangVersion>`. In C# 15, only the memory safety feature needs `preview`. Unions were preview from Preview 2 (2026-03-10) to RC 1. | S1, S5, S7, S11 |
| Still moving? | The champion issue is open, with milestone 15.0 and the label "Implemented Needs ECMA Spec". The LDM explored separate "discriminated unions" on 2026-11-30 without conclusions. | S10, S18 |
| Syntax | `public union Pet(Cat, Dog, Bird);`, optionally with a body. It can be generic and have constraints. The body cannot have instance fields, automatic properties or field-like events, or public constructors with one parameter; other constructors must call `this(...)`. Case types are any types that convert to `object`: classes, structs, interfaces, type parameters, nullable types and other unions. | S2, S8 |
| What the compiler makes of it | A plain struct, not a record struct. It has the attribute `System.Runtime.CompilerServices.UnionAttribute`, implements `System.Runtime.CompilerServices.IUnion`, and has `public object? Value { get; }` and one public constructor per case type. It always boxes values of value types. No `HasValue` or `TryGetValue` is generated; hand-written union types may add them to avoid boxing. | S2, S8 |
| Conversions | An implicit union conversion from each case type calls the constructor. An ambiguous one is an error. A user-defined implicit conversion takes priority. There are no explicit union conversions. | S2, S8 |
| Patterns | Type tests and non-null constants apply to the contents. `var`, `_` and property or positional patterns without a type apply to the union itself. This is the "syntax-directed" rule of LDM 2026-08-12. | S8, S9 |
| Exhaustiveness | A `switch` expression is exhaustive when it handles every case type. A missing one is warning CS8509, not an error. | S2, S8 (CS8509 in its examples) |
| `null` | A default union, also a field or array element that was never assigned, has `null` as its contents. If no case type can be `null`, the compiler still treats `Value` as not null and does not ask for a `null` arm, but the `switch` throws `SwitchExpressionException` at run time. With a nullable case type, a missing `null` arm is warning CS8655. | S2 |
| Runtime | `UnionAttribute` and `IUnion`, in `System.Runtime.CompilerServices`, are part of .NET 11. In Preview 2, programs still had to declare them; from which preview .NET had them is not stated. | S2, S3, S11 |
| SDK and `LangVersion` | The .NET 11 SDK; C# 15 is the default for `net11.0`. A language version newer than the default of the target framework is not supported. | S1, S4 |
| Native AOT | None of the sources says anything about unions with Native AOT, trimming or reflection. | S1 to S3, S8, S11, S12 |
| Roslyn | The feature table of Roslyn lists unions as C# 15. `dotnet/sdk` branch `release/11.0.1xx` uses Roslyn 5.12.0-1.26567.105. NuGet has the stable versions 5.12.0 and 5.13.0 and no 6.x. | S13 to S15 |
| LLVM of .NET 11 | `dotnet/runtime` branch `release/11.0` depends on the Mono LLVM tools 23.1.0-alpha.1.26603.1; `release/10.0` on 19.1.0-alpha.1.26603.2. So the 11.0 cross-compiler packs most likely carry LLVM 23. This is an inference; nobody ran their `opt`. (Confirmed by reading their strings on 2026-12-23; see "Step 3 as carried out".) NuGet has those packs in 11.0.0 and 11.0.1. | S16, S17 |

### Measured on this machine, 2026-12-21
- `C:\Program Files\dotnet` has the SDKs 8.0.425, 10.0.102 and 10.0.401, and runtimes up to 10.0.12. There is no .NET 11 SDK or runtime there.
- `packs` has `Microsoft.NETCore.App.Runtime.AOT.win-x64.Cross.android-{arm,arm64,x64,x86}` in 9.0.12, 9.0.20, 10.0.2 and 10.0.12. They came with a workload: the manifest `microsoft.net.workload.mono.toolchain.current` in `sdk-manifests/10.0.100` names them, its version 10.0.112 the packs 10.0.12.
- `csc` 5.9.0-1.26423.113 of SDK 10.0.401, on a file with two structs, `public union Pet(Cat, Dog);` and a `switch` over a `Pet`, against the `net10.0` reference assemblies:
  - `/langversion:12` and `/langversion:14`: CS8803, CS0106 and CS1001. `union` is an identifier there, and the line is read as a statement.
  - `/langversion:preview`: the declaration is parsed as a union. CS0518 says `System.Runtime.CompilerServices.IUnion` is not defined, and CS0656 says the constructor of `UnionAttribute` is missing.
- The Roslyn package 5.9.0 in the NuGet cache has `SyntaxKind.UnionDeclaration`, `UnionKeyword` and `ClosedKeyword`, `ConversionKind.Union`, `Conversion.IsUnion` and `ITypeSymbol.IsUnion`. It has no `LanguageVersion.CSharp15` and no `OperationKind` for unions. According to S5, the final `CSharp15` name and `ITypeSymbol.UnionCaseTypes` came with RC 1, so a later package is needed.

## Decision (proposed)
### 1. Unions come with all of C# 15 and .NET 11
- C# 15 is not supported against `net10.0` (S4), and a union declaration needs the two types of .NET 11 (measured). The language version, the reference assemblies, the Roslyn package and the SDK therefore move together: C# 15, `net11.0`, the Roslyn version of the new SDK's `csc`, and the newest SDK 11.0.1xx (11.0.101 today). Never `preview`, `latest` or `default`.
- The four places listed under "Why the tests compile with `/langversion:12`" move together to 15 and `net11.0`. They remain the definition of valid C#.
- Unions are the reason for the move. The other features of C# 13 to 15 become valid C#, but stay outside the subset: the allowlists of syntax and operations reject them (SS100). Each gets a fixture that shows the intended rejection: `params` collections, `field`, extension blocks and members, null-conditional assignment, partial properties and indexers, `\e`, `^` in object initializers, `allows ref struct`, `nameof` of unbound generic types (accepted since [ADR-0047](ADR-0047-everyday-forms.md)), lambda parameters with modifiers but no types, user-defined compound assignment and `++`, collection expression arguments, extension indexers, labeled `break` and `continue`, `closed` classes, non-virtual static interface members, and unions until phase 1.
- LLVM stays 19.1.0 from the packs 10.0.12, on both hosts. On Windows this needs a change first, because discovery does not check the pack (see "LLVM while the SDK moves"). A newer LLVM needs its own ADR.

### 2. Phase 1: unions of values
Implemented on 2026-12-24 with [ADR-0039](ADR-0039-patterns.md), which adds more patterns (`not`, `and`, `or`, and constants for other types than unions) and asks for an initializer where this section asks for an assignment before the first read.

A union whose case types are all values in the sense of M5 is itself a value.

Declarations:
- `union U(A, B, …);` at the level of a namespace, with or without a body. Case types are numbers, `bool`, `char`, enums, structs of the program without owners, and type parameters (which are `unmanaged`, ADR-0013). The case types must be different types.
- The body follows ADR-0012 for structs: methods, properties with bodies, indexers and operators. Constructors are rejected: C# requires them to call `this(...)`, and ADR-0012 forbids constructors that call another one.
- Generic unions such as `union Option<T>(Some<T>, None) where T : unmanaged;` get one copy per combination of type arguments, as in ADR-0013.
- Rejected: `partial`, `record`, a base list, attributes, nested declarations, and case types that are owners, `string`, `object`, interfaces, other unions or nullable types such as `int?`.

Values:
- Assignment copies, as for structs. On .NET, a copy shares the box, but nothing can change a box, so the difference cannot be observed.
- Locals, parameters by value, `ref`, `in` and `out`, results, and fields and automatic properties of classes may have a union type. Such a field or property must get its value from its initializer or from every constructor, before anything reads it (SS211). Today SS211 only covers owners and strings (`OwnershipAnalysis.IsTracked`), so its tracking must be extended to fields of union type, with negative fixtures like `string_field_read_early`.
- An implicit union conversion and `new U(x)` are accepted wherever a value of the union type is expected. The case is the one that the official compiler chose; SafeSharp takes it from the bound constructor.

Patterns:
- `switch` expressions and statements over a union with type patterns (`Cat`), declaration patterns (`Cat c`) and `_`; `is` with the same patterns, also `is not Cat`. A declaration pattern copies the contents into a new variable, like unboxing on .NET.
- Arms are tried in the order of the source, and the first one that matches wins, also when two arms test the same type after substitution (`T t` and `int i` in `U<int>`). If nothing matches, `is` is false and a `switch` statement continues after its end or at `default`, as on .NET. Only a `switch` expression fails.
- A `switch` expression over a union must have an arm for each case type or a `_` arm. Otherwise SafeSharp reports an error with a new code. The official compiler only warns (CS8509), and .NET would throw at run time. M6 already turned a warning of the official compiler into an error in the same way.
- Rejected in phase 1: `null` arms, constant, relational, `var`, property, positional and list patterns, `and`, `or`, `when`, and `switch` expressions over anything but a union.

No empty union:
- C# can make a union without contents: `default`, `new U()`, an array element, a struct field, `default` of a struct that contains a union, a nullable case type with `null`, an optional parameter whose default value is `default` or `new U()`, and a field of a class that is read before it is assigned. Phase 1 rejects all of these. Unions cannot be array elements, struct fields, `U?`, optional parameters or type arguments.
- No accepted program can then observe an empty union. Native code still tests the tag: if no arm of a `switch` expression matches, the program fails with the message `unmatched value` and status 134, where .NET throws `SwitchExpressionException` (ADR-0007). This keeps a gap in these rules from becoming undefined behaviour.

What a program cannot use:
- `Value`, `IUnion`, `UnionAttribute`, `object`, and `ToString`, `Equals`, `GetHashCode` and `GetType` of a union. With them, a program could see the box. `==` exists only if the body declares it.

### 3. Representation in MIR and LLVM
Replaced by section 4 of [ADR-0039](ADR-0039-patterns.md): a union is an ordinary struct of MIR. The following was the plan.

- MIR gets a union type: an ordered list of distinct case types after substitution of the type arguments. Tag 0 means empty; tags 1 to n follow the first occurrence of each type in the declaration.
- A tag stands for a type, not for a constructor. If `union U<T>(T, int)` is used as `U<int>`, both constructors make tag 1, as both put an `int` into the box on .NET. No pattern can tell them apart there either.
- Two MIR operations: `u = union U.k(operand)` makes a union, and the terminator `match u [k1 -> bb1(x1), k2 -> bb2, otherwise -> bbF]` reads the tag once and gives each target a copy of the contents. Nothing else reads the contents. Each tag appears at most once; lowering keeps the first arm for a tag. `otherwise` goes to the `_` arm, to the false branch of `is`, past a `switch` statement, or, for a `switch` expression without `_`, to the failure. The MIR verifier checks that contents are read only this way, so that no later analysis has to find out again which tag a place has.
- LLVM, phase 1: `{ i32, T1, …, Tn }`, one field per case, not overlapping. Making a union stores `zeroinitializer` first, then the case and the tag. A field is only ever loaded with the type it was stored with. Padding between fields can still be undefined, because LLVM fills the padding of a stored aggregate with `undef`. That is harmless as long as nothing reads a union as bytes. Unmatched tags of a `switch` expression branch to the failure block, never to `unreachable`. There are no new attributes or metadata.
- A union with overlapping storage (`{ i32, [N x iA] }`, sized for the largest case) is smaller, but needs a review of LLVM's rules for partly initialized memory and padding. It is a later optimization, to be measured first.
- Each case counts toward the limit of 1,024 fields of SS103.

### 4. Generics and the `unmanaged` constraint of ADR-0013
- The struct that C# generates has an `object?` field, so a union is never `unmanaged`, also when all of its cases are. C# itself then rejects a union as an argument for `where T : unmanaged` (CS8377; to be measured with the C# 15 compiler).
- ADR-0013 requires `unmanaged` of every type parameter, so a union can never be a type argument: no `Option<Option<int>>` and no `Samples<Pet>`. The collections of M7 do not use a constraint of C#, but their element rule, "a struct of the program", must exclude unions in phase 1.
- SafeSharp thus gets values that can be copied but are not `unmanaged`. Generic code never sees them. Whether they can become type arguments depends on ADR-0021 (owners as type arguments), proposed on 2026-12-21 and not implemented. Until then, ADR-0013 does not change.

### 5. Phase 2: unions with owners (later)
Not accepted as written ([ADR-0029](ADR-0029-decisions-and-direction.md), 2026-12-23). This section is a sketch from before M8. Phase 2 is designed again with ADR-0030, which decides how a struct or union that contains an owner is moved, and how a pattern lends or moves the contents, now that lent objects exist (ADR-0025).

- A union with a case that is an owner (a sealed class or an array) is itself an owner: assignment moves it, as in ADR-0005. `C?` stays rejected as a case type: `null` in it gives an empty union on .NET, which no type pattern matches, while a tag for `C?` would enter the arm for `C`. On .NET the reference is copied; the old variable is unusable until it is assigned again, so the difference stays hidden.
- Freeing a union frees the contents of its tag. An empty union frees nothing.
- A declaration pattern on an owner case moves the contents out, and the union then counts as moved, like a variable in M6. A type pattern without a variable moves nothing. Lending the contents to the arm instead needs the lent objects of M8 step 3.
- C# copies structs in places where it protects them (ADR-0012), for example in `readonly` fields and behind `in`. A union with an owner cannot be copied, so calls of its members in such places are rejected.
- The gate adds the Rust oracle: equivalent programs with `enum` and `Box` payloads get the same verdicts, as M6 did with `Option<Box<T>>`.

### 6. `Option<T>` and `Result<T, E>` of M7
C# unions combine types; they do not tag them. `union Result<T, E>(T, E)` could not tell `Ok` from `Err` if `T` and `E` are the same type. Each case therefore needs a type of its own, as in the example `union Option<T>(None, Some<T>)` of S2. This ADR proposes that M7 declare them as unions in its library, after phase 1:

~~~csharp
public readonly struct None { }
public readonly struct Some<T> where T : unmanaged { public Some(T value) { Value = value; } public T Value { get; } }
public union Option<T>(Some<T>, None) where T : unmanaged;
~~~

`Result<T, E>` follows with `Ok<T>` and `Err<E>`. The ADR of that M7 step decides the names and the namespace; this ADR proposes no `System` namespace, so that a type of .NET can never collide with it. The managed target gets them from the same source, compiled for `net11.0`. An option of an owner remains `C?` (ADR-0014). Until owners can be type arguments, `Option<T>` holds values only.

### 7. Native AOT
No source states whether unions work with Native AOT (see the table). The specified translation is a struct with an `object?` field, type tests and unboxing, which needs neither reflection nor code generation at run time. Nothing known conflicts with the filter of docs/04, but nothing shows that it is met, and docs/04 calls passing it necessary. Showing it needs the Native AOT compiler package, which the owner has not approved (STATUS). So phase 1 can only pass its gate if the owner approves that package first, or accepts this argument instead of a measurement (decision 10). Until then, no document claims a result.

### 8. What stays rejected
- Union types written by hand, with `[Union]`, `IUnion`, `IUnionMembers`, `HasValue` or `TryGetValue`: they need attributes and interfaces (ADR-0012). The declaration is enough, because the native representation does not box anyway.
- `closed` classes: they need inheritance (ADR-0012).
- Everything listed as rejected in sections 1, 2 and 4, and in phase 1 every union with an owner.

## Moving the pin
### Files that change
Found with `git grep -n -i -E "10\.0\.401|10\.0\.12|net10\.0|langversion|languageversion\.|Net100|Microsoft\.CodeAnalysis\.CSharp\""` on `main` at 0de5afe. The branches of M7, M8 and ADR-0015, not merged then, add files of their own (the library and its tests among them), so the search must run again on the tree that is moved. Records of past results in `docs/STATUS.md` and ADR-0015 keep their versions.

| File | Today | After |
| --- | --- | --- |
| `global.json` | `"version": "10.0.401"` | the chosen 11.0.1xx, `rollForward` `latestPatch` as now |
| `Directory.Build.props` | `TargetFramework` `net10.0`; `LangVersion` `14.0` | `net11.0`, if the owner agrees that the compiler runs on .NET 11 (decision 5); the compiler's own `LangVersion` can stay 14.0 |
| `Directory.Packages.props` | `Microsoft.CodeAnalysis.CSharp` `[5.9.0]` | the version of the new SDK's `csc` (5.12.0 expected, not verified); the test packages only if they do not support `net11.0` |
| `packages.lock.json` (9 files: `src/SafeSharp.{Analysis,Backend.LLVM,Cli,Frontend.Roslyn,IR}`, `tests/SafeSharp.{Benchmarks,IntegrationTests,UnitTests}`, `tools/linux/llvm-pack`) | key `net10.0`, Roslyn 5.9.0 | written again by `dotnet restore` |
| `src/SafeSharp.Frontend.Roslyn/RoslynFrontend.cs` | line 21 `LanguageVersion.CSharp12`; line 108 `ReferenceAssemblies.Net100` | `CSharp15`; `Net110` |
| `src/SafeSharp.Frontend.Roslyn/ReferenceAssemblies.cs` | `TargetFramework = "net10.0"`, `Net100`, "Install the .NET 10 SDK"; takes the newest pack under `packs` next to the runtime it runs on | `net11.0`, `Net110`, .NET 11. It should take the pack of the runtime version that the pinned SDK bundles, as the oracle does, not the newest one: with two 11.0 patch SDKs installed, the two would differ. Today they agree only because 10.0.12 is newer than 10.0.2. |
| `tests/SafeSharp.IntegrationTests/Harness.cs` | line 106 `ref/net10.0`, line 109 `/langversion:12`, line 118 `"tfm": "net10.0"`; `ExceptionOf` (lines 142 to 159) loads the managed program into the test process | `net11.0`, `/langversion:15`, `net11.0`. `SdkVersion`, `RuntimeVersion` and `DotNetRoot` come from MSBuild and follow by themselves. `ExceptionOf` needs the test process on .NET 11; the step 8 branch of ADR-0015 removes it. (Step 8 was merged on 2026-12-21: `ExecuteInHost` runs such a program in a host that `Compile` builds, so the host follows the pin, and the test process loads no program.) |
| `tests/SafeSharp.IntegrationTests/GateTests.cs` | lines 35 and 36: `net10.0`, `<LangVersion>12.0</LangVersion>` | `net11.0`, `15.0` |
| `tests/SafeSharp.UnitTests/FrontendTests.cs` | lines 111 to 117: CS9202 for `params ReadOnlySpan<int>` | that syntax is valid C# 15: expect SS100, and add a test that the version is exactly `CSharp15` |
| `tests/SafeSharp.UnitTests/SubsetOperationValidatorTests.cs` | line 378 `ReferenceAssemblies.Net100` | `Net110` |
| `tests/SafeSharp.Benchmarks/Program.cs` | line 203 `"tfm": "net10.0"`; line 197 `ParseText` without a version, so the package's default; line 240 loads the program into its own process | `net11.0`; `RoslynFrontend.SourceLanguageVersion` given explicitly, so that the benchmarks follow the contract too |
| `tools/cloud/setup.sh` | lines 12, 21, 23 and 24: 10.0.401, its SHA-512 and the URL of `10.0/releases.json` | `SDK_VERSION=11.0.101`; `SDK_SHA512=295c0ef8402bc44557afca3ec502aae5cff0fd3b0311e3aa617b15b04d5346bec039012c109fc27f116ab4db2b96f3af0846d72b38dfc5fd7d1aa2c0fc2d6c06` from `11.0/releases.json` (read on 2026-12-21; read again if a later 11.0.1xx is chosen). The host `builds.dotnet.microsoft.com` stays the same. |
| `tools/linux/Dockerfile` | `mcr.microsoft.com/dotnet/sdk:10.0.401-noble-amd64@sha256:0eeb52c7…` | an 11.0.1xx image on Ubuntu 24.04, with its digest. Not checked: whether such a tag exists. If .NET 11 images only exist for another Ubuntu release, the Linux host of ADR-0015 changes (glibc, gcc) and ADR-0015 must be amended. |
| `tools/linux/llvm-pack/llvm-pack.csproj` | `net10.0`, `PackageDownload` `[10.0.12]` | `net11.0`, so that SDK 11 needs no targeting pack for .NET 10. The pack stays `[10.0.12]`. |
| `docs/toolchain-lock.json` | `dotnetSdk`, `sourceLanguageVersion` `12.0`, `linuxX64.host.image`, `linuxX64.dotnetSdkCloud`, `recorded` | the new values, observed after the installation |
| `docs/decisions/ADR-0002-toolchain.md` | SDK 10.0.401, Roslyn 5.9.0, C# 12 | a note that ADR-0020 replaces these lines |
| `.github/workflows/ci.yml` (ADR-0022, added after 0de5afe) | lines 37 to 40 of the Windows job: `SDK_VERSION: 10.0.401` and `SDK_SHA512` of its `win-x64` zip, from the release metadata of 10.0.12; the job refuses an SDK that `global.json` does not pin. The Linux job installs the SDK with `tools/cloud/setup.sh`. | the chosen 11.0.1xx and the SHA-512 of its `win-x64` zip, from the release metadata of its runtime. Nothing for the Linux job beyond `setup.sh`. |
| `docs/01-language-spec.md` | §3: "proposed C# 12", "Prefer supported stable LTS SDK"; §6: pattern matching deferred, boxing rejected | C# 15, the exception for an STS SDK, and the patterns of phase 1. Boxing stays rejected for programs; that .NET boxes the contents of a union internally is stated there. |
| `docs/diagnostics.md` | | the new code for a `switch` expression that misses a case, and the failure `unmatched value` |
| `docs/STATUS.md`, `README.md` (line 84 ".NET SDK 10.0.4xx", line 102 `bin/Debug/net10.0/`), `THIRD_PARTY_NOTICES.md` (Roslyn 5.9.0), `docs/benchmarks.md` (.NET 10.0.12) | the old versions | the new ones; benchmarks measured again, or marked as measured on .NET 10 |

Unchanged: `tools/linux/bootstrap.sh` (`VERSION=10.0.12`, `LLVM_VERSION=19.1.0`), `NativeToolchain.RequiredLlvmVersion` (`19.1.0`), `CliTests.cs` line 264 (the folder of the LLVM pack, `10.0.12`), `.claude/settings.json`, and the Linux part of `THIRD_PARTY_NOTICES.md`. The Windows discovery in `NativeToolchain` changes only with decision 7.

### LLVM while the SDK moves
- Linux: the pack 10.0.12 comes from NuGet, pinned by version and by the SHA-512 of the package, independently of the SDK. Only the target framework of `llvm-pack.csproj` changes.
- Windows: discovery (`NativeToolchain.cs`, lines 206 to 218) takes the newest `Microsoft.NETCore.App.Runtime.AOT.win-x64.Cross.*` folder in `C:\Program Files\dotnet\packs` whose `opt.exe` and `llc.exe` report "LLVM version 19.1.0". It checks neither the version of the pack nor the hashes in `toolchain-lock.json`. The 10.0.12 pack came with a workload (see "Measured on this machine"), and installing SDK 11 next to it should leave it in place. But a workload update or removal can delete it, and then discovery silently takes the 10.0.2 pack if that one reports 19.1.0 too. Its binaries are not the ones in the lock file. Any newer pack that reports 19.1.0 would also win over 10.0.12. So on the laptop the pin of the pack is not enforced today, only the version of LLVM; CI enforces it.
- Linux can keep the pack 10.0.12 while the SDK moves. Windows can too, in practice, but this ADR proposes to enforce it first, as a step before the move (decision 7): get `Microsoft.NETCore.App.Runtime.AOT.win-x64.Cross.android-arm` 10.0.12 from NuGet like Linux (43,507,732 bytes), check it against the SHA-512 of the package and the SHA-256 of `opt.exe` and `llc.exe` in `llvm.nuget` of `toolchain-lock.json` (not `llvm.sha256`, which belongs to the laptop's build), as `tools/windows/bootstrap.ps1` does in CI since ADR-0022 was merged on 2026-12-22, and give its folder through `SAFESHARP_LLVM_BIN`. LLVM would then depend on no installed workload.

## Order of work
0. Now: this ADR. No code, pin or download.
1. Optional, without a download, now that the steps of ADR-0015 are merged (2026-12-22): C# 14 under SDK 10.0.401 (`csc` 5.9 knows it as a released version). This separates the effects of C# 13 and 14 from those of the SDK; the effects of C# 15 are only measured in step 3. Measure: every accepted fixture gives the same MIR, every rejected one the same diagnostics, or each difference is explained; a fixture for each feature of C# 13 and 14 is rejected for the intended reason.
2. Downloads, once the owner approves them: SDK 11.0.1xx on Windows and on the cloud VM. Measure before changing anything:
   - `csc -version` of the new SDK; whether NuGet has a stable Roslyn package of the same version.
   - That `packs/Microsoft.NETCore.App.Ref/11.0.x/ref/net11.0` contains `UnionAttribute` and `IUnion`.
   - The test program above, at C# 15 against `net11.0`: it compiles and runs. Also CS8377 for a union as an `unmanaged` type argument, CS8509 for a missing case, and `SwitchExpressionException` for a default union.
   - How Roslyn shows union conversions, `switch` arms and `is` patterns as operations (`IConversionOperation`, `ISwitchExpressionOperation`, `IDeclarationPatternOperation` or something new).
   - Which pack the Windows discovery takes with SDK 11 installed.
   - Whether MCR has an 11.0.1xx SDK image on Ubuntu 24.04, and its digest.
3. The pin moves, without unions: first the Windows LLVM pack from NuGet (decision 7), then every file in the table above, in one change. Gate: the full suite on Windows and on Linux with the same counts as before, plus the new fixtures; the same MIR as before for every accepted fixture; every C# 13 to 15 feature, `union` included, rejected with SS100.
4. Phase 1: unions of values, with their own gate (see "Test coverage"), the Native AOT check or the owner's acceptance of section 7 (decision 10), and an independent adversarial review.
5. M7: `Option<T>` and `Result<T, E>` as unions in the library.
6. Phase 2: unions with owners, after ADR-0021, and after M8 for lending the contents.

## Step 3 as carried out (2026-12-23)
On a Claude Code cloud VM (Ubuntu 24.04, 4 vCPU), branch `claude/adr20-step3-pin-move-10llk0`. Under the owner's go-ahead, this step took decisions 5 and 6 as proposed, and ADR-0029 then took them the same way: the compiler runs on `net11.0` (5), and step 1 was skipped, so step 3 measured the effects of C# 13 to 15 together (6). Against the order of work above, the pin moved before decision 7: on the laptop, LLVM still comes from whatever workload pack the discovery finds in `C:\Program Files\dotnet\packs` (see "Not done").

Measured before changing anything (step 2, Linux only):
- SDK 11.0.101 from `dotnet-sdk-11.0.101-linux-x64.tar.gz`, SHA-512 as in the table above, read again from `11.0/releases.json` on 2026-12-23 (11.0.1 of 2026-12-08 is still the latest release). Runtime 11.0.1; `csc` 5.12.0-1.26569.104 reports C# 15.0 as its default. The NuGet package 5.12.0 is the same version but not the same commit (1324e1d against d203efb), as 5.9.0 was not the same commit as the `csc` of 10.0.401 (35d9211 against e34a38d); the rule of ADR-0002 is the version.
- `packs/Microsoft.NETCore.App.Ref/11.0.1/ref/net11.0/System.Runtime.dll` names `UnionAttribute` and `IUnion`.
- LLVM of the .NET 11 packs, measured by the independent review: the strings of `tools/opt` in `Microsoft.NETCore.App.Runtime.AOT.linux-x64.Cross.android-arm` 11.0.1 and of `tools/opt.exe` in its `win-x64` twin, both from NuGet, say "LLVM version 23.1.0". Nobody ran them. The workload manifests of SDK 11.0.101 name the packs 11.0.1 (`microsoft.net.workload.mono.toolchain.current`) and 10.0.16 (`microsoft.net.workload.mono.toolchain.net10`). The strings of the 10.0.16 `opt.exe` say 19.1.0, and its SHA-256 and that of `llc.exe` are not those of `toolchain-lock.json`. The discovery of `NativeToolchain` sorts packs newest first and checks only the version line, so on a laptop where a mobile workload of SDK 11 is installed in `C:\Program Files\dotnet` it would take 10.0.16 ahead of 10.0.12, unchecked. That is the risk decision 7 removes. The second review measured more, and this step did not repeat it: the Authenticode hashes of the 10.0.16 `opt.exe` and `llc.exe`, which leave out the signature, are those of `toolchain-lock.json`, so today that pack carries the pinned build, signed again. A later pack need not.
- MCR has no SDK image of .NET 11 on Ubuntu 24.04 (`noble`), only on 26.04 (`resolute`), Alpine, Azure Linux, Nano Server and Windows Server Core. To keep the Linux host of ADR-0015, `tools/linux/Dockerfile` keeps its base image, pinned by the same digest, and adds SDK 11.0.101 from the archive above, checked by SHA-512, first on `PATH`. Not built: the Docker client is installed on this VM, but its daemon is not running, and starting it is a change to the system that needs the owner's approval.

What changed beyond the table:
- The syntax allowlist checked node kinds and tokens, so two features of C# 13 and 14 passed it. The escape sequence `\e` is a `CharacterLiteralToken` like any other, and SafeSharp accepted `'\e'`; it is now rejected with SS100 "escape sequence '\e'" (not in verbatim or raw strings, interpolated or not, where a backslash is no escape). A user-defined compound assignment (`void operator +=(int x)`) or instance `++` (C# 14) was only rejected where it was used; the declaration of an operator without `static` is now rejected by itself ("instance operators").
- A property that mixes an automatic accessor with a written one (C# 14) was rejected only by a rule of the operation validator meant for something else, with "property 'X' of type 'T' in this form". The syntax validator now rejects it with SS100 "properties that mix automatic and written accessors". Found by the independent review.
- `ReferenceAssemblies` takes the reference pack of the .NET version that the compiler was built against: the build records `BundledNETCoreAppPackageVersion` of the SDK, 11.0.1, in an assembly attribute, and the compiler loads `packs/Microsoft.NETCore.App.Ref/11.0.1/ref/net11.0` next to the runtime it runs on. It no longer takes the newest pack, and it fails closed with the folder it expected. A first version took the exact version of the running runtime, which the review found would fail wherever a newer patch runtime was installed without its SDK.
- .NET 11 changed a conversion. An unchecked conversion of a `double` or `float` that is out of range to `sbyte`, `byte`, `short`, `ushort` or `char` now gives the nearest value of the target type, and NaN gives 0: the breaking change "Floating-point conversions to small integral types are saturating" of .NET 11 (dotnet/runtime#128604). .NET 9 and 10 went through `int` and kept its lowest bits, which the frontend copied; for example `(byte)300.7` was 44 and is 255. Measured on 10.0.12 and 11.0.1, with tiered compilation on and off. The frontend now converts directly, which the backend's `llvm.fptosi.sat` and `llvm.fptoui.sat` of the target type already do (ADR-0008). Two differential fixtures expected the old values and failed on Linux and in CI until then: `differential/m5/conversions_through_int`, now `conversions_to_small_integers` (ADR-0029), and `compound_assignment_with_floating_point`, whose exit code goes from 98 to 108. Their expected output was generated again by the managed program on .NET 11.0.1. Their MIR changes, and no other accepted source's. The new fixture `differential/m5/floating_point_to_integer_at_the_borders` converts `double` and `float` to each of the nine integer types just inside and just outside each border, and the same values to an enum of each of the eight underlying types. It includes the largest `float` and `double` below 2^31, 2^32, 2^63 and 2^64, NaN, both infinities and -0, and two lines of constant casts, which Roslyn folds to 0 (after the third review and the check of its corrections: the largest `double` below 2^31 and 2^32 and the enums were added). Its expected output is that of the managed program on .NET 11.0.1, and the native program prints the same at O0 and O3. On .NET 10.0.12, compared line by line, 140 of its 182 lines differ, all in the columns of `sbyte`, `byte`, `short`, `ushort` and `char` and of the enums with those underlying types; the other columns and the constant lines are the same.
- .NET 11.0.1 does not start a program whose standard input is closed: it writes `Failed to create CoreCLR, HRESULT: 0x8007FF07` and exits with 137. On 10.0.12 a program that does not read its input ran to its end, and one that reads waited forever. ADR-0019 is updated. No test runs .NET in that case.
- Twenty-two negative fixtures in `tests/fixtures/negative/m7/csharp13_*`, `csharp14_*` and `csharp15_*`, each rejected with SS100 for the construct named in its metadata. Each compiles with the `csc` of SDK 11.0.101 at C# 15 against `net11.0`, and fails at C# 12. Fifteen fail with CS9202 alone, and the partial constructor with CS9202 among other errors. The other six fail with errors that C# 12 gives for the same text: CS8703 for the partial property and the partial event, CS0103 for `field`, CS1022 and CS1513 for the extension block and the extension indexer, and CS1001 and CS8803 for the union. Some are rejected for a construct that the feature needs and that was outside the subset before: `partial` for partial properties, events and constructors, the interface for a `ref struct` that implements one, the delegate for lambda parameters with modifiers, the collection expression for its arguments, the extension block for extension indexers. The fixtures for the `ref struct` with an interface (C# 13) and for partial events (C# 14) came after the second review, which found that the list below missed them.
- Features of C# 13 and 14 without a fixture, each outside the subset as a whole: non-virtual static members of interfaces (interfaces are rejected), `OverloadResolutionPriority` (attributes are rejected), `ref` locals and `unsafe` blocks in iterators and `async` methods (both are rejected), and the implicit conversions to spans (the library has no spans). Nobody checked this list against the complete list of features of C# 13 to 15.
- Not done: decision 7 (LLVM from NuGet on every host, WP-02) needs Windows; the discovery of `NativeToolchain` is unchanged, as the table says. The benchmarks were not measured again. The Docker image was not built.

Gate, on Linux:
- The MIR of the whole corpus, at 5d22681: `safesharp emit-mir <file> -o <file>.mir --diagnostics-format json` on each of the 809 `*.cs` files under `tests/fixtures`, `examples` and `tests/SafeSharp.Benchmarks/programs`, once with the CLI built by SDK 10.0.401 and once with the CLI of f5de808 built by SDK 11.0.101, recording the MIR, the JSON diagnostics and the exit status of each. 398 accepted and 411 rejected both times; every MIR file is identical byte for byte. The JSON diagnostics differ in one file, `differential/m7/names_of_the_library_in_the_program`, whose two CS0436 warnings name `System.Runtime, Version=11.0.0.0` instead of `10.0.0.0`.
- The same with the CLI of the corrections after the review, over the 829 files of the branch: the 809 files above give the same results as with SDK 10.0.401, except the MIR of the two fixtures of the conversion change, which is intended, and the CS0436 file. The 20 new fixtures are all rejected; their only errors are SS100, beside the warnings CS9266 (mixed accessors) and CS0649 (the union).
- The full suite, `tools/linux/bootstrap.sh test`, at SDK 10.0.401 on 5d22681 and at SDK 11.0.101 with the corrections: unit tests 1,026 and 1,039 passed, none failed; integration tests 1,786 and 1,806 passed, none failed, and the same 66 skipped, of 1,852 and 1,872. The difference is the 20 new fixtures and 13 new unit tests. The first run at SDK 11, on f5de808, failed 3 integration tests: the two fixtures of the conversion change, and `RandomProgramTests`, which failed for 12 seeds; its generator casts values such as `1e300` between all numeric types, and it passed with the correction of the conversion alone.
Gate, on Windows, in CI (ADR-0022):
- Run 51252086385 on f5de808 (`windows-2025`, image `win25-vs2026` 20261213.340.1): unit tests 1,035 passed; integration tests 1,627 passed, 5 failed and 238 skipped, of 1,870. Three failures are those of Linux above. The other two are `StackTests.Unlimited_recursion_ends_the_program` at O0 and O3: the native program wrote `start` and then ended with `0xC0000005`, an access violation, instead of `0xC00000FD`, a stack overflow. The run on `main` at 5d22681 (51232151251) passed them, on the same image, with the same Windows, MSVC, Windows SDK, 4 logical processors and 16 GiB.
- The LLVM IR of that program for Windows is the same byte for byte with the CLI of 5d22681 at SDK 10.0.401 and with that of the corrections at SDK 11.0.101 (checked on the cloud VM). `llc`, the linker and the libraries are the same too, so the executable most likely is. A research agent read the sources of .NET 10 and 11, of `vstest` and of xUnit, and found no change in what the test process passes to a child on Windows: the same creation flags, no change of the error mode, no job object unless asked for, inherited handles as before. Nobody in that chain sets `SEM_NOGPFAULTERRORBOX`.
- A research agent proposed the runner's processor as the cause: an exception frame holds the extended state of the processor, about 1.8 KB more with AVX-512, and handling an overflow with the page or two of stack that is left could then overflow again and end with an access violation. The Windows job logs its processor and AVX-512 support since ec71e75 to test this. The evidence that followed does not support it as a cause that decides by itself. Run 51260190150 on ec71e75, at SDK 11.0.101, ran on an Intel Xeon Platinum 8573C with AVX-512F and passed both cases of `StackTests`, and the whole job: unit tests 1,039 passed; integration tests 1,634 passed, none failed and 238 skipped, of 1,872. And run 51258137430 on 39a3595, a commit of `main` that changes only documents after 5d22681, failed the same two cases with `0xC0000005` at SDK 10.0.401, without the move. Runs 51249566145 (b3cd387) and 51254643052 passed them. So the failure comes and goes on `main` and on this branch alike, and its cause is not known. It is WP-16 of docs/DIRECTION.md. A stack guarantee for the program's thread with `SetThreadStackGuarantee`, as Rust's standard library and CoreCLR use, is a candidate remedy, not verified; it changes the runtime and ADR-0010, and needs its own review.

## Alternatives
- **Stay on C# 12 and write sum types by hand**, as structs with an enum tag and one field per case. Valid C# today, without a download. But it is not what the owner asked for, and the official compiler cannot check that a `switch` handles every case.
- **`/langversion:preview` with SDK 10.0.401** and `UnionAttribute` and `IUnion` declared in the program: `csc` 5.9 parses unions there (measured). Rejected: docs/01 forbids `preview`; preview semantics changed during 2026 (LDM 2026-08-12 replaced the rule for patterns), so a preview compiler is no stable oracle; and the program would have to declare types in `System.Runtime.CompilerServices`, with an attribute and an interface.
- **C# 15 against `net10.0`** with the same declarations: not supported (S4), and the same objections.
- **Wait for .NET 12**, the next LTS release, as docs/01 prefers. It is not released, and no source says what C# 16 brings. .NET 11 is supported exactly as long as .NET 10, so moving now costs no support time.
- **Box like .NET**: one allocation per union value with no observable benefit.
- **Overlapping storage from the start**: smaller, see section 3.
- **Hand-written union types without boxing**, or **`closed` hierarchies** as sum types: they need attributes, interfaces or inheritance.
- **LLVM in step with the SDK** (the 11.0 packs): most likely LLVM 23, with its own textual IR, verifier and optimizer. It needs its own ADR and the full suite at O0 and O3.

## Consequences
- The managed target needs the .NET 11 runtime, and building the compiler needs the .NET 11 SDK.
- On .NET, every union with a value case allocates a box; native code does not. Benchmarks with unions must say so.
- Valid C# grows by everything in C# 13 to 15. Programs that use it get SS100 from SafeSharp where they got CS errors before.
- Old programs should mean the same; step 1 or 3 must show it on the whole corpus.
- SafeSharp gets a kind of value that is copyable but not `unmanaged`.
- In phase 1, a `switch` over a union cannot fail at run time. In C# it can.

## Risks
- **Running work.** The ADR-0015 branches change `Harness.cs` and the fixture loader, the unmerged M7 and M8 branches add library code and tests against `net10.0`, and ADR-0021 is being written. (On 2026-12-22 the ADR-0015 branches, M7, M8 and ADR-0021, still a proposal, were merged into `main`.) Moving the pin before they are merged means conflicts in `Harness.cs`, `GateTests.cs`, `setup.sh`, the `Dockerfile` and the lock files. The owner has asked not to move it while ADR-0015 works against 10.0.401.
- **The library of M7 maps members of .NET by their exact signature.** With `net11.0`, new overloads can make C# choose another member, which then has no implementation. That fails closed (SS206), but programs that were accepted can be rejected. The library's own test that compares members with .NET finds this.
- **The library of .NET 11 can behave differently.** The differential tests compare with whatever .NET runs. For example, ADR-0024 (ADR-0016 on the M8 branch when this was written) derived the order of dictionary loops from .NET 10.0.12; its random tests fail if .NET 11 changes it.
- **Binding changes of C# 13 to 15** for syntax that already existed (`field`, span conversions and more). Both targets bind the same way, but lowering written for C# 12 could meet operations it does not expect. The operation allowlist must reject them, and step 1 or 3 measures it.
- **A young API.** The operations for unions in Roslyn are new, and their shape is not measured. The Roslyn package stays pinned exactly.
- **The language is still moving.** The specification has open questions (how `HasValue` and `TryGetValue` are found, concurrency) and contradicts itself on the null state of a default union. Discriminated unions are being explored. Phase 1 uses only the declaration and the simplest patterns, which the release documents.
- **STS.** .NET 11 support ends on 2028-11-14. The next move, probably to .NET 12, comes before that.
- **Windows LLVM** on the laptop depends on a workload that the repository does not control, and discovery does not check the pack or its hashes (see "LLVM while the SDK moves").
- **Native AOT** is not shown for unions.
- **The Linux image** for .NET 11 may not exist on Ubuntu 24.04.

## Invariants
- The language version of application sources is one exact version, the same in the frontend, the managed oracle, the projects of `GateTests`, the benchmarks and `toolchain-lock.json`. It is never `preview`, `latest` or `default`.
- The frontend and the managed oracle bind against the same reference pack: the one of the runtime version that the pinned SDK bundles.
- The Roslyn package has the version of the pinned SDK's `csc`.
- LLVM is checked for its exact version, whatever the SDK is; with decision 7, also for the hashes of the pack in the lock file.
- In MIR, the contents of a union are read only by `match`, and only in the target of the tag that was read. An unmatched tag of a `switch` expression leads to a failure, never to `unreachable`. In `is` and `switch` statements, it leads to the false branch or past the statement, as on .NET.
- In phase 1, no accepted program can make an empty union, and none can read `Value`, see a box, or compare unions without an operator of its own.

## Test coverage
Planned, nothing exists yet:
- Pin (steps 1 and 3): the full suites on Windows and Linux; the comparison of MIR and diagnostics on the whole corpus; one negative fixture for each feature of C# 13 to 15; `FrontendTests` for the exact version.
- Phase 1: fixtures `union_*` in `tests/fixtures/{differential,negative,failing}`, among them every way to make an empty union listed in section 2 (a field read before a constructor assigns it, an optional parameter, `default`, arrays), `is` and `switch` statements that match nothing, and two arms for one tag in a generic union; unit tests of the MIR verifier (contents read outside of `match`, a missing failure target); emitter tests (zero initialization, no attributes, no `unreachable`); `RandomProgramTests` with random unions and `switch` expressions, compared with .NET at O0, at O3 and with the checked heap; the Native AOT target if approved.
- Phase 2: the same, plus the Rust oracle with `enum` and `Box`.

## Decisions for the owner
1. Whether the language contract moves from C# 12 to C# 15 and the SDK from 10.0.401 to .NET 11, an STS release, against the preference for LTS in docs/01. The alternative is to wait for .NET 12.
2. When: after the running ADR-0015 steps and the M7 and M8 branches are merged (proposed), or earlier. Those merges were done on 2026-12-22.
3. The downloads: SDK 11.0.1xx on this machine and on the cloud VM; the Roslyn package and the other NuGet packages that a restore for `net11.0` needs; the MCR image for the local Linux.
4. How SDK 11 is installed on Windows: with the official installer into `C:\Program Files\dotnet`, next to 10.0.401 (a change to the system), or from the zip archive into a folder of the user, checked against its SHA-512, as `setup.sh` does on Linux. CLAUDE.md prefers local tools. With the zip, `DOTNET_ROOT` and `PATH` must point to that folder for the builds, for the tests and for `safesharp.exe`, as `setup.sh` arranges on Linux. The folder must not be under `%LOCALAPPDATA%`, which the Claude app virtualizes.
5. Whether the compiler itself moves to `net11.0` (proposed) or stays on `net10.0`. Staying costs more than the targeting pack of .NET 10 under SDK 11: the benchmarks load programs built for `net11.0` into their own process (and `Harness.ExceptionOf` did, until step 8 of ADR-0015 removed it), which a .NET 10 runtime most likely cannot do, and `ReferenceAssemblies` searches for the reference pack next to the runtime it runs on.
6. Whether step 1 (C# 14 under the current SDK) happens.
7. Whether the laptop gets its LLVM pack from NuGet before the move, as Linux does with `tools/linux/bootstrap.sh` and the Windows job of CI with `tools/windows/bootstrap.ps1` (proposed; one download of 43.5 MB). This is the same as the open question of ADR-0022.
8. The scope of phase 1: unions of values without empty unions, as proposed; or empty unions allowed with the failure of .NET at run time.
9. Whether M7 declares `Option<T>` and `Result<T, E>` as unions.
10. For the Native AOT filter: approve the Native AOT compiler package before phase 1 passes its gate, or accept the argument of section 7 instead of a measurement.

Decisions 8 and 9, and the rules of sections 2 to 6, are language decisions that the owner delegated on 2026-12-16. They are listed because they only make sense together with 1.

### Taken on 2026-12-23
By the owner ("Do it!") for 1 to 3, and by [ADR-0029](ADR-0029-decisions-and-direction.md) for the rest, under the authority that the owner gave that day. With them this ADR is accepted, except section 5.
1. Yes: C# 15 and .NET 11.
2. Now.
3. Approved.
4. From the zip archive, checked against its SHA-512, into a folder of the user that is not under `%LOCALAPPDATA%`, by `tools/windows/bootstrap.ps1`. No installer.
5. The compiler runs on `net11.0`.
6. Step 1 is not done; step 3 measured C# 13 to 15 together.
7. Yes, and on every host: LLVM comes from NuGet, and discovery no longer looks in `C:\Program Files\dotnet\packs` (WP-02 in docs/DIRECTION.md). This also answers the open question of ADR-0022.
8. As proposed: unions of values, and no empty union.
9. Yes, and only as unions: ADR-0028 is accepted with its option A, and the struct of its option B is not built.
10. The Native AOT compiler package is approved. Phase 1 measures unions with it.

## Open questions
- Whether a later C# adds tagged unions with a syntax of its own (LDM 2026-11-30), and how SafeSharp follows.
- Unions with `string` cases: strings are copied in SafeSharp, but phase 1 leaves them out.
- Constant and relational patterns over unions.
- Overlapping storage, and a smaller tag.
- The namespace of `Option<T>` and `Result<T, E>`. Answered by ADR-0029 for ADR-0028: `SafeSharp`.
- Whether unions can become type arguments (ADR-0021).

## Sources
Read on 2026-12-21. Dates are those that the pages give.
- S1. What's new in C# 15. https://learn.microsoft.com/dotnet/csharp/whats-new/csharp-15 (ms.date 2026-11-10, updated 2026-11-19)
- S2. Union types, C# reference. https://learn.microsoft.com/dotnet/csharp/language-reference/builtin-types/union (ms.date 2026-10-19, updated 2026-10-23)
- S3. What's new in .NET 11. https://learn.microsoft.com/dotnet/core/whats-new/dotnet-11/overview (ms.date 2026-11-10, updated 2026-12-01)
- S4. Configure the C# language version. https://learn.microsoft.com/dotnet/csharp/language-reference/configure-language-version (ms.date 2026-01-16, updated 2026-11-26)
- S5. C# in .NET 11 RC 1, release notes. https://github.com/dotnet/core/blob/main/release-notes/11.0/preview/rc1/csharp.md (RC 1 released 2026-09-08)
- S6. Release metadata. https://builds.dotnet.microsoft.com/dotnet/release-metadata/11.0/releases.json and https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json (latest release 11.0.1 of 2026-12-08)
- S7. .NET 11 releases. https://github.com/dotnet/core/blob/main/release-notes/11.0/README.md
- S8. Unions, feature specification. https://github.com/dotnet/csharplang/blob/main/proposals/csharp-15.0/unions.md (last commit 2026-08-18)
- S9. LDM 2026-08-12. https://github.com/dotnet/csharplang/blob/main/meetings/2026/LDM-2026-08-12.md
- S10. Champion issue "Unions". https://github.com/dotnet/csharplang/issues/9662
- S11. "Explore union types in C# 15". https://devblogs.microsoft.com/dotnet/csharp-15-union-types/ (2026-04-02)
- S12. "Announcing .NET 11". https://devblogs.microsoft.com/dotnet/announcing-dotnet-11/ (2026-11-10)
- S13. Roslyn, language feature status. https://github.com/dotnet/roslyn/blob/main/docs/Language%20Feature%20Status.md
- S14. `dotnet/sdk`, branch `release/11.0.1xx`, `eng/Version.Details.xml`. https://github.com/dotnet/sdk/blob/release/11.0.1xx/eng/Version.Details.xml
- S15. NuGet versions of Microsoft.CodeAnalysis.CSharp. https://api.nuget.org/v3-flatcontainer/microsoft.codeanalysis.csharp/index.json
- S16. `dotnet/runtime`, `eng/Version.Details.xml` on `release/11.0` and `release/10.0`. https://github.com/dotnet/runtime/blob/release/11.0/eng/Version.Details.xml
- S17. NuGet versions of the cross-compiler packs. https://api.nuget.org/v3-flatcontainer/microsoft.netcore.app.runtime.aot.win-x64.cross.android-arm/index.json and the same for `linux-x64`
- S18. LDM 2026-11-30. https://github.com/dotnet/csharplang/blob/main/meetings/2026/LDM-2026-11-30.md
