# 02 — Compiler architecture and implementation guidance

## Architecture
Source .cs -> Roslyn (parse/bind/type-check) -> semantic subset validation -> typed MIR -> MIR verifier -> ownership/loan analysis -> drop elaboration -> verified MIR -> LLVM lowering -> LLVM verifier + optimization -> object -> native linker/executable.
Managed path: same .cs + same API surface -> ordinary dotnet build/run. Optional analyzer uses same verifier engine; do not duplicate semantics in a second analyzer.
Rust is an external oracle, not a runtime dependency of native binaries.

Proposed repo:
~~~text
SafeSharp.sln (or supported solution format)
global.json
Directory.Build.props
Directory.Packages.props
src/
  SafeSharp.Cli/
  SafeSharp.Frontend.Roslyn/
  SafeSharp.IR/
  SafeSharp.Analysis/
  SafeSharp.Backend.LLVM/
  SafeSharp.Core/              # future shared API contracts and managed impl
tests/
  SafeSharp.UnitTests/
  SafeSharp.IntegrationTests/
  fixtures/positive/
  fixtures/negative/
  fixtures/differential/
  fixtures/upstream-rust/
  fixtures/codegen/
  Benchmarks/
docs/
  decisions/
  STATUS.md
tools/                         # repeatable build/test, upstream pinning
examples/
THIRD_PARTY_NOTICES.md
~~~
Small solution is fine initially; dependencies should point inward. Use immutable typed IDs (LocalId, BlockId, PlaceId, LoanId, MethodId, TypeId). Keep diagnostics independent of backend. C# production code; scripting only for build/test infrastructure. Do not introduce microservices/HTTP/DB, complex DI, or excessive abstraction. Test harness should also be C# where practical.

## Frontend
Use Microsoft.CodeAnalysis.CSharp (Roslyn packages pinned). Build CSharpCompilation with pinned parse/options and reference assemblies for target framework; resolve references from installed SDK packs or project-local references (do not use arbitrary host assemblies as native implementations). Fail on C# errors. Resolve IMethodSymbol/ILocalSymbol/ ITypeSymbol using SymbolEqualityComparer not names or source text. IOperation and ControlFlowGraph are useful, but not a complete semantic IR for ownership; inspect actual shapes, captures, regions, hidden operations and invocation conversions. Prefer explicit lowering after allowlisting; use syntax spans for diagnostics. Verify all nested nodes/operations/conversions and types, including compiler-synthesized operations, and reject unsupported implicit ones (boxing, dynamic, ambiguous conversions, user operators). A syntax-only walker is insufficient.

Allowlist framework methods precisely by signature + containing symbol/assembly identity; no broad System.* acceptance. User methods must have bodies in analyzed compilation. Reject unsafe/extern or unverifiable calls. Check aliases, evaluation order, constant values, short-circuit, field receiver, nullable and overflow settings. No silently ignored attributes; allowlist recognized attributes only. Reject conditional compilation directives outside a later documented configuration policy.

## Typed MIR inspired by rustc
Use first-class places instead of raw LLVM values: Place(root local, projections[]). In early milestones only local and scalar field projections; use abstract object allocation identities via unique ownership of live roots; alias conservatively. Separate typed rvalues, operands (Copy, Move, Const), statements, terminators, scopes, and storage lifetime.
Example format (not stable, design before implementation):
~~~text
fn Main() -> i32
  locals: _0: i32(return), _1: Own<Box>, _2: Own<Box>
  bb0:
    StorageLive(_1)
    _1 = Allocate(Box)
    _1.Value = Const(41)
    StorageLive(_2)
    _2 = Move(_1)
    _2.Value = Binary(Add, Copy(_2.Value), Const(1))
    _0 = Copy(_2.Value)
    Drop(_2)
    StorageDead(_2)
    StorageDead(_1)
    Return
~~~
Before drop elaboration represent scope-exit edges and logical lifetime actions explicitly. No drop for moved source. Use temporaries to enforce C# evaluation order (including calls/assignments) and make effects explicit. CFG terminators Branch/CondBranch/Return/Call as appropriate, no implicit fallthrough. Borrow statements represent LoanId + kind + borrowed place + destination reference + region. For POC no SSA mandatory: use mutable locals and lower to LLVM alloca/load/store; mem2reg later. Do not perform ownership analysis on LLVM IR after it lost source-level abstractions.

MIR verifier must validate type consistency, valid blocks/targets, terminators, initialization, local scope, legal operations, reachable exits, no use of references outside loan permissions, allocation/drop contracts. Validate before and after transformations; no backend access for an invalid graph. Produce deterministic MIR dumps and JSON diagnostics for tests.

State after M7:
- A place is a local with any number of projections: field, element, or the referent of a reference. `Replace` stores an owner in a place that already has one. `Check` checks an index, or whether there is an object, earlier than the access, where C# does.
- `Nullable(owner)` is a type of its own. The projection `NonNull` and the value `Unwrap` lead to the object, and both check for null at run time. `Take` moves an owner out of a place and leaves null, `IsNull` compares, and `Rebind` lets a reference go on to a part of what it refers to ([ADR-0014](decisions/ADR-0014-nullable-owners.md)).
- `Hold` is a loan without a reference. It keeps an object, which C# has already loaded, in its place until the statement has used it, or, in the declaration of a reference, as long as that reference.
- MIR has no enums, properties, constructors or type parameters. Lowering turns enums into integers, members into methods, and every combination of type arguments into its own classes and methods.
- Whether a method changes its object, and whether an expression can replace an owner, is inferred over the call graph in the frontend (`MethodEffects`). The MIR verifier checks the first: a method that has a shared reference to its object cannot change it, and nothing can replace an object through a reference to it, which is what lowering makes `this` of a class. It cannot check the second. An error there could give a program another result than on .NET, but no access to freed memory, because MIR computes every place at the moment of the access.
- SS209 and SS210 are reported during lowering, because the MIR verifier rejects such programs. The analyses only run if there are none.
- Three analyses run on MIR. `OwnershipAnalysis` tracks owners and the parts that were moved out of objects, and inserts frees. `BorrowAnalysis` tracks loans. `NullAnalysis` proves that there is an object before each use, and only runs if the other two find no error, because it relies on their rules. They share `ForwardAnalysis`, the fixed-point iteration.
- The verifier checks types, owners and loans again, but neither the proofs about null nor the moved parts. An error there could end a program with a failure, or give it another result than on .NET, but no access to freed memory.
- The collections of .NET are programs in the subset, embedded in the frontend and checked when a program uses one of them. `StandardLibrary` finds the implementation of a member of .NET by its exact signature, and lowering uses it in its place ([ADR-0023](decisions/ADR-0023-library.md)). The terminator `fail` ends the program with a message. Only the library contains it. The library compares and hashes values with the methods of its class `Values`, which lowering replaces by code for each type ([ADR-0024](decisions/ADR-0024-dictionaries-and-sets.md)).
- A string is a counted owner in MIR, although it is a value in C# ([ADR-0027](decisions/ADR-0027-runtime-strings.md)). Every copy in C# is `Share(place)`, and every place gives its share back with `drop`, so the verifier proves the count by proving that each owner is released exactly once. `SharedValues` computes from the fields which structs contain strings; the verifier, the analyses and the emitter all ask it. `Join`, `Repeat` and `NewArray` create strings and arrays of them. After the diagnostics, `StringLending` turns string parameters that are only read into shared references, and runs the analyses again on the result ([ADR-0042](decisions/ADR-0042-lent-strings.md)).
- A struct with an object, array or collection moves as a whole ([ADR-0030](decisions/ADR-0030-kinds.md), section 7). `SharedValues` says for each struct whether it is copied, shared or moved. Moving one out of a field leaves zero there, so the owner of the field can always drop it. Chains of objects through structs are freed without recursion, as `ClassGroups` looks through structs.
- An interface with objects ([ADR-0051](decisions/ADR-0051-objects-behind-interfaces.md)) is a `MirClass` with `Implementers`, and its owner is the address of the object. The objects of these classes start with the number of their class. `IsClass` compares it, `Upcast` and `Downcast` change the type of an owner, and the projection `As` leads to the object as one of its class; the last two check the number at run time. A call through an interface calls a method that `MethodLowerer.LowerDispatch` generates: a test for each class and a direct call.
- `ClassGroups` finds the classes whose objects can contain each other. The backend frees such objects in a loop, with one additional field per object as the link.

## Ownership analysis
Forward fixed-point over CFG, worklist to convergence. Track per ownership root may/must initialization or states Uninit, Live, Moved, MaybeLive plus separate possible active loans. Model copyable scalar values separately. At joins a value usable only if definitely initialized on every reachable predecessor; maybe moved is not usable. Track reachability and loops (including back edges); reject unsupported cases or prove all paths sound. A naive visited set or tree walk is unsound.

Transfer:
- Allocate requires valid destination, initializes exactly one owner; no alias duplication.
- Move consumes definitely live source, rejects overlapping active loans, initializes destination; reject live destination in M2. Moves invalidate source access, not just reads. Copy only allowed for Copy types.
- Read/mutate requires valid initialized place and no conflicting loan (except via authorized loan).
- Drop only for owned, initialized storage and no live loan overlapping; no drop transferred handles.
- Return moves ownership out if owner result; otherwise compute return value before dropping remaining initialized owners.
- Call verifies all argument contracts and their overlap, transfers moves, establishes loans, checks transitive effects from analyzed bodies/signatures; no unknown ownership.
- A live loan is not proof of correct memory unless referent storage also definitely lives through loan end.
- Conditional ownership: conservatively reject if current drop handling cannot represent conditional liveness. When implemented use drop flags (initialize true on successful alloc/move in, false on move out/drop) and guarded cleanup per path, not unconditional free or leaking paths.
- Drop elaboration includes normal return, block exits, break/continue and future exceptions. Verify drop order and exactly-once ownership destruction; drops should occur only after loans end. For POC free only memory, no user side effects.

## Borrow analysis
Since M8, loans end at the last use of their reference ([ADR-0025](decisions/ADR-0025-lifetimes.md)). Lowering marks no end for local references. `ReferenceLiveness`, a backward fixed point over the control flow graph, inserts `storage_dead` after the last use on each path, and on the edges where a reference is no longer live. `BorrowAnalysis` stays a forward analysis: a reference holds the loan of its place and every loan of the references on the way to it, and a call result holds the loans of the arguments for references that are not `scoped`. The MIR verifier does not compute liveness; it checks the result like any other program, so a reference that ends too early is an error there.

MIR has two kinds of references to an owner, with different types ([ADR-0025](decisions/ADR-0025-lifetimes.md#references-to-objects)). A reference to a place (`ref`, `in`) stands for a variable, field or element; an exclusive one can replace or take the owner there. A reference to an object (`lent ref`, `lent in`) stands for the object in the place; it can only change the parts of the object. `this` of a class, a lent object, and the array or collection of a `foreach` loop are references to objects. `this` of a struct is one to a place. In native code, both are the address of the place. The MIR verifier forbids writing, replacing or taking the object behind a reference to an object, and borrowing it exclusively as a place. A call passes an argument only as the declared type of the parameter. So a lent object stays with its owner, also during every call that gets it.

A span is a third kind of reference ([ADR-0050](decisions/ADR-0050-spans.md)): one to a slice, a number of elements inside of an array or a string. In native code it is an address and a length. `BorrowRange` makes one from an array, a string or another slice and checks the range, and `ConstSlice` one of constant data. The statement `Split` binds two exclusive ones to the two sides of a position, and is the only way to have two that come from the same place at the same time.

A method that lends null returns a reference to a constant null place. A lending method that callers use both ways becomes two MIR methods, one lending exclusively and one shared. `LentObjects` infers which methods lend and which uses need an exclusive loan, over the call graph like `MethodEffects`.

The rest of this section is the original plan of M3.

Represent loans independently of owner state. Each loan has place, kind Shared/Exclusive, originating span, scope, reference local or call. At conflict-check:
1. determine overlapping places via conservative alias model; whole root overlaps all projections,
2. reject read if overlapping exclusive loan, write/move/drop/new exclusive if any overlap, new shared if exclusive overlap,
3. accesses through authorized loan obey permissions and referent is live,
4. reference cannot outlive referent or escape checker.
At joins conservatively union possible loans, scoped exit kills matching loans only. Account for argument evaluation/order and conflicts across a complete invocation. A reference is not an owned allocation. Disallow copying exclusive reference handles initially. Full alias model must account for reference slots, projections, derefs, borrowed owners, temporary lifetimes and generic types as features expand; unknown overlap is conflict.

For NLL milestone (done in M8 without region constraints, see ADR-0025): compute backward liveness at program points, build region constraints (loan validity, outlives relationships, universal signature lifetimes), solve to fixed point; track both use-liveness and drop-liveness when destructors added. Model reborrows and expiration/invalidations; compare equivalent Rust compile tests. Do not implement NLL as simplistic last textual use. A precision improvement must not weaken soundness. Formalize inference/transfer rules in ADR before coding.

Threads and locks came with [ADR-0038](decisions/ADR-0038-threads.md); what follows was written before. Concurrency is NOT part of initial POC. No threads, locks or sharing through statics. Later distinguish sendable ownership from shareable immutable/synchronized state (transitive structural capability model analogous to Rust Send/Sync), verified thread spawning/capture, atomics memory ordering, unsafe boundary. Borrow checking alone does not make arbitrary native/managed external calls race-free.

## LLVM backend
First emit textual LLVM IR from C# (inspectable, easy golden tests) or use matching LLVMSharp/libLLVM bindings; milestone 0 compare installed versions and choose. Both count as independent C# compiler backend; not a C/Rust transpiler. Proposed initial use of textual LLVM + pinned clang linker to reduce integration friction; later LLVMSharp for typed module building and optimization. Validate IR with compatible LLVM verifier (e.g. opt -passes=verify -disable-output file.ll on versions supporting syntax; inspect actual tool help), then compile/link with clang. Never pass source to shell through unsafe interpolation. Use ProcessStartInfo.ArgumentList, timeouts, output capture and exit codes. Pin target triple/data layout/toolchain; begin Linux x86-64 if VM supports it, otherwise select one target and record. Calling convention of native Main compatible with host ABI. Test with debug and release options. No reliance on managed runtime in binary, verify dynamic dependencies/symbols. libc allocator/linker allowed; no GC library.

LLVM hazards checklist:
- unchecked int arithmetic uses wrapping operations without nsw/nuw; checked operations explicit traps/overflow intrinsics when supported.
- bool representation and branch value consistent; comparisons signed as C# int semantics.
- no uninitialized loads, invalid alignment, out-of-range shift count, poison/undef misuse, invalid pointer arithmetic or dereference. inbounds GEP only after proof of bounds/provenance. Do not assume runtime reference identity/address is observable.
- layout use target sizes/alignment, check total allocation size and multiplication/addition, null allocation guard, zero initialization; drop correct address with matching allocator; indexing safe even for zero length.
- noalias/readonly/nonnull/dereferenceable/alignment only with LLVM-contract proof, not simply because a C# parameter is ref or in. Avoid them until correctness established. LLVM verifier checks structure, not semantic UB.
- do not claim IR should match rustc byte-for-byte: mangling, target features, ABIs and language semantics differ. For equivalent computations inspect semantic results and selected codegen invariants.

Native runtime: initially standard allocator via known ABI plus compiler-generated drop. Runtime helpers/intrinsics implemented in C# subset or thin controlled ABI declarations with explicit contracts; no requirement to write OS, linker, libc or LLVM themselves in C#. Avoid a bespoke general runtime. Use counters in test configuration (alloc/free and live count) plus sanitizers/Valgrind as supplementary checks. No raw user pointers at initial target.

## CLI contract (proposed)
~~~text
safesharp check Program.cs --diagnostics-format json
safesharp contracts Program.cs
safesharp emit-mir Program.cs -o program.mir
safesharp emit-llvm Program.cs -o program.ll
safesharp emit-llvm Program.cs -o -
safesharp build Program.cs -o program --opt 0
safesharp build Program.cs -o program --opt 3
safesharp --version
~~~
Help, exit 0 on success, nonzero on diagnostics/toolchain failure, stable machine-readable diagnostic code/span/message, no successful native artifact on rejected source. Use temp output then atomically publish. `-o -` writes the text of `emit-mir` and `emit-llvm` to standard output instead; with `build` or with JSON diagnostics it is a usage error (ADR-0029, 2.9). `contracts` prints what `MethodEffects` and `LentObjects` inferred, from the same objects that lowering asks, see [contracts.md](contracts.md); it writes to standard output unless `-o` names a file. Preserve filename/line/column. E.g. SS100 UnsupportedFeature, SS200 UseAfterMove, SS201 MoveWhileBorrowed, SS202 ConflictingBorrow, SS203 LoanEscapes, SS204 MaybeMoved, SS205 InvalidDrop (internal), SS206 UnverifiedCall, SS300 BackendError. IDs illustrative; document stable meanings. Do not fabricate successful compilation. Later provide dotnet tool packaging, Roslyn analyzer, VS Code/Visual Studio integration, debug info, cross-platform builds.
