# Rules

## 1. Naming Conventions & `this.` Qualification
- **No `snake_case` or underscores in identifiers.** Use `MaxHealth`, never `_maxHealth`, `_MaxHealth`, or `MAX_HEALTH`.
- **Exceptions (only these):**
  - Godot virtual method overrides, which begin with `_` (`_Ready`, `_EnterTree`, `_ExitTree`, `_Process`, `_PhysicsProcess`, `_Input`, `_UnhandledInput`, `_Draw`, `_GuiInput`, `_Notification`, `_IntegrationForces`, etc.). The `_` prefix is allowed only on overrides of Godot virtuals, never on your own methods.
  - Discards (`_`, `out _`, `(_, _) =>`).
- **`PascalCase`:** classes, structs, enums, namespaces, methods, properties, constants, fields, events, local functions. Prefix interfaces with `I`. Prefix type parameters with `T` (`TState`).
- **`camelCase`:** locals and parameters (`float deltaTime`, `int currentScore`).
- **Mandatory `this.`:** always prefix instance field, property, method, and event access with `this.`. Static members and constants are accessed via the type name (`Constants.MaxSpeed`). Underscore-prefixed fields are forbidden because `this.` already distinguishes members from locals.
- **Verification:** `.editorconfig` naming rules may not catch mid-word underscores or ALL_CAPS. Verify with test identifiers (`Max_Health`, `MAX_HEALTH`) and, if they pass, treat this rule as manually enforced and check it in review.

## 2. Build & Verification Loop
- **Build:** run `dotnet build` after any C# file modification. A task is not complete while any warning or error remains.
- **Format:** run `dotnet format --verify-no-changes` before finishing.
- **Godot partial classes:**
  - Every class inheriting from `GodotObject` (including `Node`, `Resource`, `RefCounted`) must be `partial`, as must any class containing a nested Godot class. Never remove `partial`.

## 3. Node References & Scene Wiring
- **Call down, signal up.** A node may call methods on children it owns, through `[Export]` references or unique-name lookups. It must not call methods on its parent or siblings. Communicate upward and sideways with signals or events (see §5, §7).
- **Never** use path-style strings such as `GetNode<Sprite2D>("Visuals/Body/Sprite2D")`.
- **Fail fast:** in `_Ready()`, validate every required `[Export]` reference with `ArgumentNullException.ThrowIfNull(this.NodeName);`.

## 4. Performance & Memory (Zero-Allocation Hot Paths)
Hot paths: `_Process`, `_PhysicsProcess`, `_Input`, `_UnhandledInput`, `_IntegrationForces`, per-frame signal handlers, and any tight loop.
- **No heap allocations in hot paths:**
  - No `new` of classes, no capturing lambdas or closures, no string building or interpolation.
  - No LINQ.
  - No `GetNode()`/`GetTree()` lookups. Cache in `_Ready()`.
  - No `GetChildren()` (allocates a new array each call).
  - No `foreach` over interface-typed collections (boxing). Use arrays or `List<T>`.
- **Cache `StringName`s.** String literals passed to Godot APIs (`Input.IsActionPressed("jump")`, `EmitSignal`) convert to `StringName` and may allocate on each call. 
- **Avoid per-frame `EmitSignal`** where possible, since it allocates a `Variant` argument array. Emit on state change, not every frame.
- **Vectors:** `Vector2`/`Vector3` are stack-allocated structs. Allocation risk comes from boxing, not from `new Vector2(...)`.
- **Tooling:** use a heap-allocation analyzer or `BannedApiAnalyzers` to enforce this. Prose rules alone are not reliable.

## 5. Signals & Lifecycle Management
- **Subscribe in `_EnterTree()`, unsubscribe in `_ExitTree()`.** Every `+=` needs a matching `-=`. `_Ready()` runs once, but nodes can leave and re-enter the tree (pooling, reparenting), so `_Ready`/`_ExitTree` pairing loses events.
- **No lambdas or anonymous methods as subscribers.** They cannot be unsubscribed. Use named methods.

## 6. Architecture & Code Cleanliness
- **Decouple logic from `Node`:** keep `Node` scripts thin (input, animation, audio, physics triggers). Put state machines, combat math, inventory, and game rules in plain C# classes (POCOs) with no `using Godot;`.
- **Enforce the boundary structurally:** POCOs live in a separate class library with no GodotSharp reference, plus a test project. Use `System.Numerics` types or primitives in POCOs and convert at the Node boundary.
- **Logging in POCOs:** POCOs do not call `Dbg`. They throw exceptions or use an injected `IGameLogger` (a boundary interface and the one sanctioned exception to the single-implementation rule in §7). `Dbg.Print(...)` is the project's Godot-side logging wrapper and must be defined once in `Core/Dbg.cs`.
- **Small files:** keep hand-written scripts under 250 lines (generated code excluded). Split into composable child nodes (`HealthComponent`, `MovementComponent`).
- **Exceptions:**
  - Never write empty `catch` blocks or catch `Exception` broadly (`CA1031`).
  - Catch specific types and either handle them meaningfully or log and rethrow. Logging and continuing counts as swallowing.
- **Threading:** do not call Godot APIs from background threads. Use `CallDeferred` to marshal back to the main thread.
- **Shared Resources:** `Resource` instances are shared by default. Do not mutate them at runtime unless you call `Duplicate()` first.

## 7. Design Patterns & Architecture Triggers
- **Plan before coding:** before a non-trivial feature, state which design pattern - Decorator, Builder, Factory, etc - apply and why, or state that none apply.
- **Guardrails:**
  - Try to follow SOLID and DRY principles.
  - No interfaces or factories for a single implementation (exception: the `IGameLogger` boundary seam in §6).
  - No catch-all `*Manager` classes. Autoload singletons need a specific, narrow responsibility and name.

## 8. Definition of Done
- [ ] `dotnet build` is clean (no warnings, no errors).
- [ ] `dotnet format --verify-no-changes` passes.
- [ ] No `snake_case` or underscores outside the allowed exceptions.
- [ ] Every `+=` has a matching `-=` in `_ExitTree()`.
- [ ] No allocations added to hot paths.
- [ ] Required `[Export]` references are validated in `_Ready()`.
- [ ] Hand-written scripts are under 250 lines.
## 9. Agreed conventions (accumulated in review, Nov 2026)

- **Rule priority:** Titans.csproj outranks .editorconfig. A csproj-enforced diagnostic is fixed in code, never silenced in .editorconfig. Titans.csproj is owner-locked: Ember edits it only for changes the owner explicitly authorizes (the Titans.Core ProjectReference, 2026-11-28, is such an edit). The csproj `SonarQubeExclude` metadata is not honored by the standalone analyzer in a plain `dotnet build`, so it is mirrored as .editorconfig sections for `Titans.Game/data/**`, `Titans.Game/maps/**`, `Titans.Game/riders/**`.
- **Constructors initialize:** auto-property defaults are never property initializers - initialize in the constructor. A default on a property that can later be set null must not mask the null (`RadarView.Range = 160f`, `Projectile.OwnerId = ""` were the cases). Static state keeps the `Init*()` seed pattern.
- **Simplicity gate:** if a change needs a lot of unnatural code (~50+ lines of special-casing, hardcoded per-scenario IF branches), debate the request or ask for confirmation before implementing; state the simpler alternative.
- **Anchor principle:** a value tied to a specific element is derived from that element's reference size. Only pure conventions become named constants; a constant goes global only if the same value AND the same meaning are used across files (identical literals with different meanings, like 3.2 in two places, are not one constant).
- **Rounding:** use round values (3, 3.5) instead of 3.2-style values; round the range rather than each number (3.2/2.8 becomes 3/3.5, never both to 3); move adjustments in round steps (0.5, 1, 1.5). Collapse imperceptible differences - no separate branches or values for differences that are not noticeable.
- **No exclusions:** magic numbers become named constants everywhere, including data tables (RiderSpec) and test fixtures (Harness). A single-use threshold in a condition and a material/geometry recipe value get a name whether they appear once or ten times. Formula numbers may stay only with a comment explaining how they were chosen.
- **Enums, not strings** for body parts, weapon slots, weapon types, screen names, rider identities, camera modes, icon kinds. Defended exceptions: bone names stay string constants (external data that must match the FBX skeleton by name); env var names and wire-format values are constants in EnvVars; resource paths are Paths constants; string-to-enum parsing at CLI boundaries is fine; capture tags are CaptureTags constants.
- **Generic engine:** no per-rider, per-weapon or per-map identity conditionals in engine code; behaviour differences live in data. Map data and its builder live in one file per map under `Titans.Game/maps/`; per-rider layouts one file per rider under `Titans.Game/riders/`; shared files hold only generic helpers. When functionality is removed, its obsolete code is deleted with it, and the removal is proven by grepping the result for the forbidden pattern.
- **Logging:** everything through the Dbg helper (Dbg.Print gated, Dbg.Err always). No direct GD.Print/GD.PrintErr anywhere else.
- **Switch over ternary chains (owner, 2026-12-27):** use a `switch` statement or switch expression whenever a condition branches on one value into three or more outcomes - it is more readable than a chained `? :`. A single ternary for a two-way choice stays fine.
- **Enum placement:** an enum used by one class only (its own state machine phases, tabs, steps) stays a `private` nested enum in that class. An enum shared across classes or carrying game data (weapon types, houses, part ids) lives in the shared definitions (`Titans.Core` / `Titans.Game/data/`), never duplicated per class.
- **Usings over fully qualified names:** `List<T>` with a using directive, never `System.Collections.Generic.List<T>` inline (same for Action, Task, etc.).
- **Verification:** a build counts only when its exit code is 0 AND the log says "0 Error(s)" AND the dll hash actually changed. `dotnet format --verify-no-changes` must pass. A visual fix counts only when a captured rendered frame shows it, judged by numbers measured on the frame; when a rendered frame contradicts the code, instrument the RENDERED state at capture time, not the values the code assigns. A fix on the flow (menu) path is verified by driving the flow path, not a harness shortcut.
- **Git:** within a multi-part build, commit each logical implementation step as its own commit; push once at the end per delivery, one commit at a time.

## 10. Step-3 architecture decisions (2026-11-28)

- **Projects:** `Titans.Core` class library (no GodotSharp reference) holds the POCO components; `Titans.Tests` is the xUnit test project. Patterns: Composition, State, Strategy, Observer (observer interfaces with named-method subscribers in Core, Godot signals at the Node layer), Factory as the rider construction seam.
- **State machines:** Stateless (NuGet) inside Titans.Core. The scene StateMachine node and its state nodes are composition shells; transition rules live in Core.
- **Rider scene:** Map (Scene) -> Rider (CharacterBody3D) -> StateMachine, Model (Node3D) -> LegsPivot/TorsoPivot -> part nodes. The CharacterBody3D is a shell: it never calls MoveAndSlide - locomotion stays the procedural gait (world-locked feet, IK) over the analytic heightfield (HeightAt), and rider separation stays the analytic Gap rule. The body carries one capsule for coarse presence queries only.
- **Parts and mounts:** parts are bone ranges of one skinned mesh, so part nodes are BoneAttachment3D carrying a WeaponMount (Marker3D) and a PartComponent. WeaponMount is enabled/disabled by a flag from the rider spec. Hit attribution stays analytic (bone-derived part volumes in Core); no per-part physics collision shapes.
- **One rider implementation:** player and NPC riders are the same component set. A RiderController in Core emits a per-tick command (throttle, turn, torso target, fire-group triggers, thruster); PlayerController translates input into commands, AiController (perception -> utility selector -> orders) emits the same commands. No player-only code paths in rider behaviour.
- **NPC AI:** no engine-coupled AI library. LimboAI was evaluated and set aside - its C# support requires a custom engine module build. Fluid HTN is the named candidate if mission-level planning outgrows the utility selector.
- **No Shutdown state:** shutdown is not a game mechanic; the rider states are the ones the game has (Idle/Walk/Run/Dead, with limp/crawl as gait modifiers).
