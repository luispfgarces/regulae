# Regulae Agents Manifest

**Author**: luispfgarces  
**Version**: 1.0.0  
**Created**: 2026-12-01  
**Repository**: https://github.com/luispfgarces/regulae 
**License**: See LICENSE.md for current license information  

---

## Overview

Regulae is a generic rules engine library that allows defining, managing, and evaluating rules for complex business scenarios using its' C# APIs. The system provides a unified API surface while supporting multiple evaluation strategies (interpreted/compiled), data source providers (in-memory, MongoDB), and the RQL (Regulae Query Language).

### Core Capabilities

| Capability | Description |
|------------|-------------|
| Rule Management | Add, update, activate, deactivate rules with priority-based ordering |
| Ruleset Organization | Group rules into logical collections that ensure related rules are evaluated together  |
| Condition Evaluation | Match rules against runtime conditions (string, int, decimal, bool) |
| Multiple Strategies | Support both interpreted and compiled expression trees for conditions evaluation |
| Data Source Abstraction | Pluggable providers via IRulesSource interface pattern |
| Middleware Pipeline | Cross-cutting concerns (caching, compilation) without touching providers |

---

## Agent Guidelines

### Code Quality Principles

1. **Dependency Injection**: All core components inject via args object pattern (e.g. `RulesEngineArgs`)
2. **Async-First Design**: Public APIs use `ValueTask` or async/await patterns
3. **Strict Type Safety**: Internal types implement `IEquatable<T>` for collection operations
4. **Validation-First Entry Points**: Controllers validate inputs before processing

### Architecture Principles

1. **Separation of Concerns**: Data access (IRulesSource) decoupled from business logic (RulesEngine)
2. **Middleware Composition**: Cross-cutting concerns wrapped via IRulesSourceMiddleware pattern
3. **Compile-Time Optimization**: Options support Compiled/Interpreted strategies for performance
4. **Pluggable Providers**: IRulesDataSource abstraction allows swapping storage backends

### Workflow Patterns

1. **Rule Lifecycle Flow**: `AddRuleAsync` → Validates (IRuleAddController) → Optional Ruleset creation → Persistence
2. **Evaluation Pattern**: `MatchOneAsync/MatchManyAsync` → Orders rules → Evaluates against conditions
3. **Search Pattern**: `SearchAsync` → Validates args → Filters active rules → Returns matches

---

## Communication Protocol

### Decision Recording

Agents must record all significant architectural decisions with:
- **Decision Type**: Design change, implementation detail, tradeoff acknowledgment
- **Impact Level**: Low (behavior preserved), Medium (interface change), High (architecture change)
- **Justification**: Technical reasoning, evidence from codebase patterns

### Plan Submission Requirements

Proposals must include:
1. **Objective**: Clear intent statement
2. **Scope**: Files affected, behaviors modified
3. **Rationale**: Decision justification with evidence
4. **Verification**: Test cases or checks to confirm correctness

Artifacts submitted to `agent://<id>` for review; rejected proposals receive feedback referencing decision records.

---

## Artifacts

### Agent Output Locations

| Artifact Type | Location | Purpose |
|---------------|----------|---------|
| Execution Reports | `agent://<id>/model` | Completed task summaries |
| Plan Proposals | `agent://<id>` (via write) | Review-ready documents |
| Debugging Artifacts | N/A (in-process only) | Stack traces, diagnostics |

### Documentation Generation

Documentation artifacts:
- **Location**: repository root
- **Files**: `AGENTS.md`, `.agents/ARCHITECTURE.md`
- **Format**: Markdown with structured sections and cross-references

---

## Critical Files & References

### Core Implementation

| File | Purpose | Lines of Interest |
|------|---------|-------------------|
| `src/Regulae/IRulesEngine.cs` | Public API interface | 11-158 |
| `src/Regulae/RulesEngine.cs` | Main implementation | 20-366 |
| `src/Regulae/Source/IRulesSource.cs` | Data source abstraction | Full file |
| `src/Regulae/Source/RulesSource.cs` | Source with middleware chain | Full file |

### Evaluation Components

| File | Purpose | Lines of Interest |
|------|---------|-------------------|
| `src/Regulae/Evaluation/Compiled/...` | Compiled strategy implementation | Full files |
| `src/Regulae/Evaluation/Interpreted/...` | Interpreted execution engine | Full files |
| `src/Regulae/Rql/Pipeline/*.cs` | RQL scan, parse, interpret, and assist pipeline components | Full files |

### Data Source Providers

| File | Purpose | Lines of Interest |
|------|---------|-------------------|
| `src/Regulae/IRulesDataSource.cs`     | Provider interface        | Full file                  |
| `src/Regulae.Providers.MongoDb/...` | MongoDB provider | Full files |
| `src/Regulae/Providers/InMemory/...` | In-memory provider | Full files |

### Analyzers

| File | Purpose | Lines of Interest |
|------|---------|-------------------|
| `src/Regulae.Analyzers/...` | Code analysis rules and code fixes | Full files |

### Test Infrastructure

| File Type | Purpose | Verification Pattern |
|-----------|---------|---------------------|
| `tests/Regulae*.Tests/*.cs` | Unit tests for each project | xUnit + FluentAssertions |
| `tests/Regulae*.IntegrationTests/*.cs` | Integration tests | xUnit + FluentAssertions + All project classes, interfaces, structs, etc, interconnected  |
| `tests/Regulae.BenchmarkTests/*.cs`                                      | Performance benchmark tests                  | Console program running BenchmarkDotNet                            |
