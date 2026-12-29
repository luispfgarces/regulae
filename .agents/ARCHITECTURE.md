# Regulae System Architecture

**Generated**: 2026-12-01  
**Status**: Reference documentation - not a source file  

---

## Core layer

The core layer contains the core rules evaluation logic:
- Evaluation: match or search rules according date(s) and given conditions
    - Evaluation strategies
    - Priority resolution criteria
- Management: add, update, and re-order rules
- Caching: cache parts of the rules evaluation logic to deliver better performance results

### Evaluation

```
Input: Ruleset, DateRange, Conditions → RulesMatchList
    │
    ▼
┌───────────────────────┐
│ Filter by Active Flag │ (rule.Active == active parameter)
└───────────┬───────────┘
            │
    ┌───────▼────────────────────────────────────┐
    │ EvalRule                                   │
    │                                            │
    │ return rule.Active && conditionsEvalEngine │
    │    Eval(rootCondition, conditions)         │
    └───────┬────────────────────────────────────┘
            │
    ┌───────▼─────────────────────────────┐
    │ Ordered ruleset traversal (EvalAll) │
    │ or priority-resolved single match   │
    └─────────────────────────────────────┘
```

#### Evaluation strategies

The evaluation engine matches rules against runtime conditions using two strategies: interpreted (token-by-token execution) and compiled (expression tree build & compilation).

#### Priority Resolution Criteria

Rule ordering uses `PriorityCriterias` with two selection modes:

| Mode | Order Direction | Use Case |
|------|-----------------|----------|
| `SmallestNumber` | Ascending (lowest priority first) | Find most specific match |
| `LargestNumber` | Descending (highest priority first) | Default: most important rule wins |

### Management

Rule and condition lifecycle management via controllers with validation gates.

```
┌────────────────────┐     ┌──────────────────────┐
│ IRuleAddController │     │IRuleUpdateController │
│ - Validate args    │     │- Validate update     │
│ - Check ruleset    │     │- Check rule exists   │
│ - Add/Move/Delete  │     │- Activate/Deactivate │
└─────────┬──────────┘     └──────────┬───────────┘
          │                           │
          ▼                           ▼
    ┌─────────────────┐     ┌──────────────────────┐
    │ AddRuleAsync    │     │ UpdateRuleAsync      │
    │ (delegates to)  │     │ (validate → delegate)│
    └────────┬────────┘     └──────────┬───────────┘
             │                         │
             ▼                         ▼
    ┌────────────────────┐   ┌────────────────────┐
    │ RulesSource        │   │ RulesSource        │
    │ (middleware chain) │   │ (middleware chain) │
    └────────────────────┘   └────────────────────┘
```

**Lifecycle Operations**:
1. **Add Rule**: Validates arguments → Creates ruleset if enabled → Persists via RulesSource
2. **Update Rule**: Validates update request → Activates/deactivates → Removes on flag change
3. **Activate/Deactivate**: Sets `rule.Active` flag, persists immediately

---

## Persistence Layer

The persistence layer provides the primary interface for rule/condition creation, update, and retrieval operations. It uses a **two-layer abstraction pattern**:

### IRulesSource

```
┌─────────────────────────────────────────┐
│ IRulesSource (RulesEngine-facing API)   │
│ - ValueTask-based asynchronous methods  │
│ - Compile-time strategies (Compiled/    │
│   Interpreted)                          │
└───────────────┬─────────────────────────┘
                │
    ┌───────────▼───────────────────────────┐
    │ RulesSource (with Middleware support) │
    │ - IRulesSourceMiddleware              │
    │ - Compilation middleware              │
    │ - Caching middleware                  │
    └───────────┬───────────────────────────┘
                │
    ┌───────────▼────────────────┐
    │ IRulesDataSource (Backend) │
    │ - InMemoryProvider         │
    │ - MongoDbProvider          │
    └────────────────────────────┘
```

**IRulesSource Interface** (`src/Regulae/Source/IRulesSource.cs`) defines the public API surface with operations for:
- `SaveRulesAsync`: Save the rules added, updated and moved by one operation, all together
- `CreateConditionAsync`: Add data conditions
- `CreateRulesetAsync`: Group rules into logical sets
- `GetConditionsAsync`, `GetRulesAsync`, `GetRulesetsAsync`: Retrieve stored data

**Middleware Chain**: The `RulesSource` implementation wraps `IRulesDataSource` with a pipeline of `IRulesSourceMiddleware`. Each operation creates a **closure-based delegate chain** where middlewares wrap the previous action, allowing existing middlewares:
- CompilationRulesSourceMiddleware: Translates conditions to expression trees
- CacheRulesSourceMiddleware: Stores and retrieves results from memory

### IRulesDataSource

**IRulesDataSource Interface** (`src/Regulae/IRulesDataSource.cs`) defines the public API surface with operations for a particular persistence provider. Exposed methods are:
- `CreateConditionAsync`: Add a condition to be persisted
- `CreateRulesetAsync`: Add a ruleset to be persisted
- `GetConditionsAsync`: Gets all conditions available
- `GetRulesAsync`: Gets rules for a particular ruleset in a dates interval
- `GetRulesByAsync`: Gets rules for various filters
- `GetRulesetsAsync`: Gets all rulesets available
- `SaveRulesAsync`: Persists a batch of new rules, updated rules and priority changes. Each provider manages its own transaction

### Persistence Providers

Two data storage providers are supported through the pluggable provider architecture:

#### In-Memory Provider (`src/Regulae/Providers/InMemory/`)

```
┌──────────────────────────┐     ┌─────────────────────────────────┐
│ InMemoryRulesStorage     │     │ InMemoryProviderRulesDataSource │
│                          │     │                                 │
│ - ConcurrentDictionary   |     | (wrapper)                       |
| for O(1) lookups         │     |                                 |
│ - Thread-safe operations |     |                                 │
└──────────────────────────┘     └─────────────────────────────────┘
```

#### MongoDB Provider (`src/Regulae.Providers.MongoDb/`)

```
┌────────────────────────────────┐
│ MongoDbProviderRulesDataSource │
│                                │
│ - Async collections            │
│ - Driver-based operations      │
└────────────────────────────────┘
```

Both implement `IRulesDataSource` interface, abstracting differences while maintaining consistent API surface.

---

## Rule Query Language (RQL) Layer

The RQL (Regulae Query Language) layer transforms RQl source code into an executable Abstract Syntax Tree (AST). The pipeline follows a chain-of-responsibility design pattern.

### Parser Pipeline Flow

```
RQL Source Code
    │
    ▼
┌─────────────────────┐
│ Tokenizer           │ → List<Token> (40+ token types)
│ (TokenScanner.cs)   │
└─────────────────────┘
    │
    ▼
┌─────────────────────────────────────────┐
│ Multi-layer Parser                      │ → List<Statement> (Regulae.Rql.Ast classes - 30+ expression/statement types)
│ - Rule/Condition expressions            │
│ - AND/OR/NOT operators                  │
│ - FOR loops over arrays/objects         │
│ (Parser.cs with IParseStrategyProvider) │
└─────────────────────────────────────────┘
    │
    ▼
┌──────────────────────────────┐
│ Interpreter                  │ → InterpretResult (with List<IResult> per each statement executed)
│ (Visits the AST tree)        │
└──────────────────────────────┘
```

**Key Files**:
- `src/Regulae.Rql/Pipeline/Scan/TokenScanner.cs` - Lexical analysis
- `src/Regulae.Rql/Pipeline/Parse/Parser.cs` - Parse strategy orchestrator
- `src/Regulae.Rql/Pipeline/Parse/Strategies/*.cs` - 18+ parse strategies in subdirectories
- `src/Regulae.Rql/Pipeline/Interpret/Interpreter.cs` - Executes the RQL statements by visiting each AST node
- `src/Regulae.Rql/Ast/*` - AST representation classes

---

## Data Flow Summary

```mermaid
flowchart TD
    User[Client Application]
    subgraph Core
        RulesEngineBuilder[Rules Engine Builder]
        RulesEngine[Rules Engine]
    end

    subgraph DataIngestion
        RulesSource[Rules Source]
        CacheMiddleware[Caching Middleware]
        CompileMiddleware[Compilation Middleware]
    end

    subgraph Persistence
        DataSource[IRulesDataSource]
        InMemoryProvider[InMemory Provider]
        MongoDbProvider[MongoDB Provider]
    end

    subgraph Evaluation
        EvaluationStrategy{Evaluation strategy?}
        CompiledConditionsEvalStrategy[Compiled Conditions Eval]
        InterpretedConditionsEvalStrategy[Interpreted Conditions Eval]
    end

    subgraph RQL
        RqlEngine[RQL Engine]
        TokenScanner[Token Scanner]
        Parser[Parser]
        Interpreter[Interpreter]
    end

    User -->|Build| RulesEngineBuilder
    RulesEngineBuilder -->|New| RulesEngine
    User -->|MatchOneAsync/MatchManyAsync| RulesEngine
    
    RulesEngine -->|GetRulesAsync| RulesSource
    RulesEngine -->|GetRulesetsAsync| RulesSource
    RulesEngine -->|GetConditionsAsync| RulesSource
    
    RulesSource -.Optional middleware.-> CacheMiddleware
    CacheMiddleware -.Optional middleware.-> CompileMiddleware
    CompileMiddleware --> DataSource
    DataSource --> InMemoryProvider
    DataSource --> MongoDbProvider

    RulesEngine --> EvaluationStrategy
    EvaluationStrategy -->|Compiled| CompiledConditionsEvalStrategy
    EvaluationStrategy -->|Interpreted| InterpretedConditionsEvalStrategy

    User -->|GetRqlEngine| RulesEngine
    RulesEngine -->|Execute| RqlEngine
    RqlEngine --Scan (Text)--> TokenScanner
    TokenScanner --Parse (Tokens)--> Parser
    Parser --Interpret (AST)--> Interpreter
    Interpreter -->|Execute| RulesEngine
```

---

## Verification Strategy

Test infrastructure follows component-specific patterns:

| Component | Test Project | Pattern | Framework |
|-----------|--------------|---------|-----------|
| RulesEngine | `Regulae.Tests` | xUnit unit tests with Moq mocks | xUnit + FluentAssertions |
| IRulesSource | `Regulae.IntegrationTests` | Real data source (InMemory/Mongo) | xUnit + FluentAssertions |
| RQL Parser | `Regulae.Rql.Tests` | Property-based parsing tests | xUnit + ExpressionTranslator |
| MongoDB Provider | `Regulae.Providers.MongoDb.Tests` | Mocked collection/cursor operations | xUnit + Moq |
| Benchmarks | `Regulae.BenchmarkTests` | Performance characterization | BenchmarkDotNet 0.15.8 |
