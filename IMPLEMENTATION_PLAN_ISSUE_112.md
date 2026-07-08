# Issue #112: Database Persistence Implementation Plan

## Executive Summary

This document provides a detailed, step-by-step implementation plan for Issue #112: Database Persistence. The goal is to transform the TrueCommerce.Api project into a production-ready system with robust database persistence, comprehensive error handling, graceful degradation, query capabilities, and thorough testing.

**Current State:**
- ✅ Database entities exist (TriagedEvent, ResolutionTrace, ToolCallRecord, etc.)
- ✅ EF Core DbContext configured with all entities
- ✅ Migrations created with seed data
- ✅ Docker-compose.yml has SQL Server connection string
- ❌ Synchronous SaveChanges() instead of async
- ❌ No connection retry logic
- ❌ No repository pattern
- ❌ No query endpoints for historical data
- ❌ Minimal error handling and graceful degradation
- ❌ No database indexes for query performance
- ❌ Limited test coverage for persistence scenarios

---

## Phase 1: Foundation Infrastructure (Tasks 1-4)
**Goal:** Build the core infrastructure for resilient database operations

### Task 1: Create Connection Retry Policy with Exponential Backoff
**Priority:** CRITICAL  
**Estimated Effort:** 3-4 hours  
**Files to Create:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Resilience\RetryPolicy.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Resilience\RetryPolicyOptions.cs`

**Files to Modify:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Program.cs`

**What to Implement:**
- `RetryPolicy` class with static factory methods
- `RetryPolicyOptions` configuration class with:
  - Initial delay: 100ms
  - Backoff multiplier: 2.0
  - Max delay: 1.6s
  - Max retry attempts: configurable (default 5)
- Exponential backoff calculation: delay = min(initial * 2^attempt, maxDelay)
- Use Polly for robust implementation or custom implementation with `System.Threading.Timer`
- Handle `SqlException`, `TimeoutException`, `OperationCanceledException`

**Dependencies:**
- None (this is foundational)

**Key Code Points:**
```csharp
// Example retry sequence:
// Attempt 1: 100ms
// Attempt 2: 200ms
// Attempt 3: 400ms
// Attempt 4: 800ms
// Attempt 5: 1600ms
```

**Edge Cases:**
- Connection string validity before retrying
- Transient vs. permanent database errors (don't retry on login failures)
- Thread cancellation during retry wait
- Database availability check before retry attempts

---

### Task 2: Create Database Persistence Logger Utility
**Priority:** HIGH  
**Estimated Effort:** 2-3 hours  
**Files to Create:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Logging\DatabaseOperationLogger.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Logging\DatabaseOperationLogEntry.cs`

**What to Implement:**
- Structured logging for database operations with:
  - Operation type (Insert, Update, Upsert, Query, etc.)
  - Entity type being persisted
  - Duration in milliseconds
  - Success/failure status
  - Error details if failed
  - Retry count if applicable
- Use ILogger from Microsoft.Extensions.Logging
- Log levels: Information for successful operations, Warning for retry attempts, Error for failures
- Include timestamp, correlation ID support

**Dependencies:**
- RetryPolicy (from Task 1)
- ILogger infrastructure

**Key Code Points:**
- Timestamp correlation with application logs
- Sensitive data filtering (don't log full JSON payloads for TriagedEvents)
- Performance metrics for database operations

---

### Task 3: Create Graceful Degradation Handler
**Priority:** HIGH  
**Estimated Effort:** 2-3 hours  
**Files to Create:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Resilience\PersistenceFailureHandler.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Resilience\PersistenceFailureContext.cs`

**What to Implement:**
- `PersistenceFailureHandler` that:
  - Catches database exceptions in services
  - Logs the failure with operation context
  - Returns to caller without throwing (graceful degradation)
  - Optionally queues failed records for retry (in-memory queue for now)
  - Tracks metrics on persistence failures
- `PersistenceFailureContext` containing:
  - Original exception
  - Operation being attempted
  - Entity type
  - Timestamp
  - Request context (correlation ID)
- Mechanism to expose failed operations to operators via API endpoint

**Dependencies:**
- DatabaseOperationLogger (from Task 2)
- RetryPolicy (from Task 1)

**Key Code Points:**
- API endpoints don't fail due to persistence errors
- Resilience pattern: circuit breaker for cascading failures
- Silent failure logging to system log stream
- Dead letter queue for analysis

---

### Task 4: Extend SystemLogStream for Database Events
**Priority:** MEDIUM  
**Estimated Effort:** 1-2 hours  
**Files to Modify:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Application\SystemLogStream.cs`

**What to Implement:**
- Add category filtering (e.g., "Database", "Persistence")
- Enhance log entry with additional metadata fields:
  - Entity type
  - Operation type
  - Duration
  - Retry count
- Implement log streaming for database events specifically

**Dependencies:**
- DatabaseOperationLogger

---

## Phase 2: Repository Pattern & Data Access (Tasks 5-10)
**Goal:** Implement the repository pattern for type-safe, tested data access

### Task 5: Create Repository Base Class and Interfaces
**Priority:** HIGH  
**Estimated Effort:** 3-4 hours  
**Files to Create:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Repositories\IRepository.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Repositories\Repository.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Repositories\ITriagedEventRepository.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Repositories\IResolutionTraceRepository.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Repositories\IToolCallRecordRepository.cs`

**What to Implement:**
- Generic `IRepository<T>` interface with:
  - `AddAsync(T entity)`
  - `UpdateAsync(T entity)`
  - `GetByIdAsync(Guid id)`
  - `GetAllAsync()`
  - `DeleteAsync(Guid id)`
  - `SaveChangesAsync(CancellationToken)` using new async SaveChangesAsync
- Generic `Repository<T>` base class implementing `IRepository<T>`
- Specialized repository interfaces extending `IRepository<T>`:
  - `ITriagedEventRepository`: GetRecentAsync(int count), GetByCorrelationIdAsync(string correlationId), etc.
  - `IResolutionTraceRepository`: GetByAnomalyIdAsync(Guid anomalyId), GetRecentAsync(int count), etc.
  - `IToolCallRecordRepository`: GetByResolutionTraceIdAsync(Guid traceId), etc.
- All database operations wrapped with retry logic and error handling

**Dependencies:**
- RetryPolicy (from Task 1)
- DatabaseOperationLogger (from Task 2)
- PersistenceFailureHandler (from Task 3)

**Key Code Points:**
- All database operations must be async
- Use `ConfigureAwait(false)` for library code
- Consistent error handling across all repositories
- Logging around each database operation
- Support for cancellation tokens

---

### Task 6: Implement Specialized Repository Classes
**Priority:** HIGH  
**Estimated Effort:** 4-5 hours  
**Files to Create:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Repositories\TriagedEventRepository.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Repositories\ResolutionTraceRepository.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Repositories\ToolCallRecordRepository.cs`

**What to Implement:**

**TriagedEventRepository:**
- `GetRecentAsync(int count, CancellationToken)` - returns most recent N triage results, ordered by CreatedAtUtc DESC
- `GetByCorrelationIdAsync(string correlationId, CancellationToken)` - returns all triaged events for correlation
- `GetByPartnerIdAsync(Guid partnerId, DateTimeOffset since, CancellationToken)` - filtered by partner and date range
- `GetBySeverityAsync(int severity, int count, CancellationToken)` - returns recent events by severity level
- Proper `AsNoTracking()` for read-only queries

**ResolutionTraceRepository:**
- `GetByAnomalyIdAsync(Guid anomalyId, CancellationToken)` - returns all resolution attempts for an anomaly
- `GetRecentAsync(int count, CancellationToken)` - returns most recent N resolution traces
- `GetByPartnerId Async(Guid partnerId, DateTimeOffset since, CancellationToken)` - filtered by partner and date
- `GetByResolutionStateAsync(string state, int count, CancellationToken)` - returns traces by state (Escalated, Resolved, etc.)
- Eager loading of related ToolCallRecords

**ToolCallRecordRepository:**
- `GetByResolutionTraceIdAsync(Guid traceId, CancellationToken)` - returns all tool calls for a trace
- `GetFailedCallsAsync(int count, CancellationToken)` - returns failed tool executions
- `GetByToolNameAsync(string toolName, DateTimeOffset since, CancellationToken)` - tool usage analytics

**Dependencies:**
- ITriagedEventRepository, IResolutionTraceRepository, IToolCallRecordRepository (from Task 5)
- RetryPolicy, DatabaseOperationLogger, PersistenceFailureHandler

**Key Code Points:**
- Pagination support for large result sets
- Proper use of async/await and ConfigureAwait(false)
- SQL query optimization (includes, projections, lazy loading prevention)
- Consistent error handling and logging

---

### Task 7: Create Unit of Work Pattern (Optional but Recommended)
**Priority:** MEDIUM  
**Estimated Effort:** 2-3 hours  
**Files to Create:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Repositories\IUnitOfWork.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Repositories\UnitOfWork.cs`

**What to Implement:**
- `IUnitOfWork` interface containing:
  - `ITriagedEventRepository TriagedEvents { get; }`
  - `IResolutionTraceRepository ResolutionTraces { get; }`
  - `IToolCallRecordRepository ToolCallRecords { get; }`
  - `SaveChangesAsync(CancellationToken)`
  - `BeginTransactionAsync(CancellationToken)`
  - `CommitTransactionAsync(CancellationToken)`
  - `RollbackTransactionAsync(CancellationToken)`
- `UnitOfWork` implementation with:
  - Lazy-loaded repository instances
  - Transaction management
  - DbContext lifecycle management

**Dependencies:**
- All repository implementations (from Tasks 5-6)
- RetryPolicy

**Key Code Points:**
- Transaction support for multi-entity operations
- Proper disposal pattern
- Async transaction handling

---

### Task 8: Update DbContext with Query Optimizations
**Priority:** MEDIUM  
**Estimated Effort:** 1-2 hours  
**Files to Modify:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\TrueCommerceDbContext.cs`

**What to Implement:**
- Add database indexes in `OnModelCreating` method:
  - TriagedEvents: (PartnerId, CreatedAtUtc DESC) for filtering by partner and recent
  - TriagedEvents: (CorrelationId) for correlation lookups
  - ResolutionTraces: (AnomalyId) for anomaly resolution history
  - ResolutionTraces: (PartnerId, CreatedAtUtc DESC) for recent resolutions per partner
  - ResolutionTraces: (ResolutionState) for status filtering
  - ToolCallRecords: (ResolutionTraceId) for trace lookups
  - ToolCallRecords: (ToolName) for tool usage analytics
- Configure entity relationships (if needed)
- Add query filters for soft delete (if implemented)

**Dependencies:**
- None (DbContext already exists)

**Key Code Points:**
```csharp
// Example index configuration
modelBuilder.Entity<TriagedEvent>()
    .HasIndex(e => new { e.PartnerId, e.CreatedAtUtc })
    .IsDescending(false, true)
    .HasDatabaseName("IX_TriagedEvents_PartnerId_CreatedAtUtc");
```

---

### Task 9: Register Repositories in Dependency Injection
**Priority:** HIGH  
**Estimated Effort:** 1-2 hours  
**Files to Modify:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Program.cs`

**What to Implement:**
- Register all repositories as scoped services:
  ```csharp
  builder.Services.AddScoped<ITriagedEventRepository, TriagedEventRepository>();
  builder.Services.AddScoped<IResolutionTraceRepository, ResolutionTraceRepository>();
  builder.Services.AddScoped<IToolCallRecordRepository, ToolCallRecordRepository>();
  builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
  ```
- Register retry policy as singleton
- Register logger utility as singleton
- Register persistence failure handler as singleton

**Dependencies:**
- All repository classes and infrastructure components

---

### Task 10: Create Database Query DTO Classes
**Priority:** MEDIUM  
**Estimated Effort:** 1-2 hours  
**Files to Create:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Application\DTOs\TriageHistoryDto.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Application\DTOs\ResolutionHistoryDto.cs`

**What to Implement:**
- `TriageHistoryDto` with flattened TriagedEvent data
- `ResolutionHistoryDto` with ResolutionTrace and related ToolCallRecords
- Mapping methods or extension methods for entity-to-DTO conversion
- Pagination support (take, skip, total count)

**Dependencies:**
- Entity classes

---

## Phase 3: Service Updates (Tasks 11-12)
**Goal:** Update services to use async operations and repositories

### Task 11: Update EventsTriageService to Use SaveChangesAsync and Retry Logic
**Priority:** CRITICAL  
**Estimated Effort:** 2-3 hours  
**Files to Modify:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Application\Services\EventsTriageService.cs`

**What to Implement:**
- Replace `dbContext.SaveChanges()` with `await dbContext.SaveChangesAsync(cancellationToken)`
- Wrap in retry logic using `RetryPolicy`
- Add error handling with `PersistenceFailureHandler`
- Enhance logging with `DatabaseOperationLogger`
- Graceful degradation: return response even if persistence fails
- Support for CancellationToken throughout

**Key Changes:**
```csharp
// Before:
dbContext.SaveChanges();

// After:
await RetryPolicy.ExecuteAsync(
    async () => await dbContext.SaveChangesAsync(cancellationToken),
    _logger,
    entity: triageEvent);
```

**Dependencies:**
- RetryPolicy, DatabaseOperationLogger, PersistenceFailureHandler
- TriagedEventRepository

---

### Task 12: Update AnomalyResolutionService to Use SaveChangesAsync and Retry Logic
**Priority:** CRITICAL  
**Estimated Effort:** 2-3 hours  
**Files to Modify:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Application\Services\AnomalyResolutionService.cs`

**What to Implement:**
- Replace `dbContext.SaveChanges()` with `await dbContext.SaveChangesAsync(cancellationToken)`
- Wrap in retry logic
- Split the big Save operation into:
  1. Save ResolutionTrace with retry
  2. Save ToolCallRecords with retry
  3. Update Anomaly with retry
- Each operation can be retried independently
- Graceful degradation: return response even if some operations fail
- Enhanced logging and error tracking

**Key Changes:**
- Consider using transaction if multiple operations must succeed together
- Or allow partial success (e.g., trace saved but tool calls failed)
- Document the behavior clearly

**Dependencies:**
- All infrastructure from Phase 1 and Phase 2

---

## Phase 4: Query Endpoints (Tasks 13-15)
**Goal:** Provide API endpoints for querying historical data

### Task 13: Add Query Methods to OperationalController
**Priority:** HIGH  
**Estimated Effort:** 3-4 hours  
**Files to Modify:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Controllers\OperationalController.cs`

**New Endpoints to Add:**

**GET /operational/triage-history**
- Query parameters: `take=50`, `since=<ISO8601 datetime>`, `partnerId=<guid>`
- Returns: Paginated list of `TriageHistoryDto`
- Uses: `ITriagedEventRepository.GetRecentAsync()`
- Logging: Log query parameters and result count

**GET /operational/triage-history/{id}**
- Path parameter: `id` (TriagedEvent ID)
- Returns: Single `TriageHistoryDto` with full evidence
- Uses: `ITriagedEventRepository.GetByIdAsync()`
- Logging: Log retrieval attempt

**GET /operational/resolution-history**
- Query parameters: `take=50`, `since=<ISO8601 datetime>`, `partnerId=<guid>`
- Returns: Paginated list of `ResolutionHistoryDto` with nested ToolCallRecords
- Uses: `IResolutionTraceRepository.GetRecentAsync()`
- Logging: Log query parameters

**GET /operational/resolution-history/{id}**
- Path parameter: `id` (ResolutionTrace ID)
- Returns: Single `ResolutionHistoryDto` with all ToolCallRecords
- Uses: `IResolutionTraceRepository.GetByIdAsync()` with eager-loaded ToolCallRecords
- Logging: Log retrieval attempt

**Additional Endpoints (Optional):**
- `GET /operational/triage-history/partner/{partnerId}` - Get all triage events for a partner
- `GET /operational/resolution-history/anomaly/{anomalyId}` - Get all resolution attempts for an anomaly
- `GET /operational/tool-calls/trace/{traceId}` - Get tool calls for a resolution trace

**Dependencies:**
- All repositories from Phase 2
- DTO classes from Task 10

**Key Code Points:**
- Consistent error handling (404 for not found, 400 for bad parameters)
- Pagination support with defaults
- Response compression for large result sets
- Proper HTTP status codes and content types

---

### Task 14: Add Filtering and Search Capabilities
**Priority:** MEDIUM  
**Estimated Effort:** 2-3 hours  
**Files to Create:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Application\Query\TriageHistoryQuery.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Application\Query\ResolutionHistoryQuery.cs`

**What to Implement:**
- Filter criteria classes for queryable operations:
  - TriageHistoryQuery: by PartnerId, Severity, ErrorCategory, DateRange, CorrelationId
  - ResolutionHistoryQuery: by PartnerId, ResolutionState, AnomalyId, DateRange
- Repository methods accepting filter criteria
- Examples:
  - `GetAsync(TriageHistoryQuery query, CancellationToken)`
  - `GetAsync(ResolutionHistoryQuery query, CancellationToken)`

**Dependencies:**
- Repository interfaces and implementations

---

### Task 15: Add Pagination Helper
**Priority:** MEDIUM  
**Estimated Effort:** 1-2 hours  
**Files to Create:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Application\DTOs\PagedResult.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Query\PaginationHelper.cs`

**What to Implement:**
- `PagedResult<T>` DTO containing:
  - `List<T> Items`
  - `int TotalCount`
  - `int PageNumber`
  - `int PageSize`
  - `int TotalPages` (computed)
- `PaginationHelper` with:
  - Validation (page >= 1, size > 0)
  - Calculation of skip/take values
  - Async methods for paginated queries

**Dependencies:**
- DTOs

---

## Phase 5: Testing (Tasks 16-19)
**Goal:** Comprehensive test coverage for persistence layer

### Task 16: Create Integration Tests for Repositories
**Priority:** HIGH  
**Estimated Effort:** 4-5 hours  
**Files to Create:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\tests\TrueCommerce.Api.Tests\Infrastructure\Repositories\TriagedEventRepositoryTests.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\tests\TrueCommerce.Api.Tests\Infrastructure\Repositories\ResolutionTraceRepositoryTests.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\tests\TrueCommerce.Api.Tests\Infrastructure\Repositories\ToolCallRecordRepositoryTests.cs`

**Test Cases for Each Repository:**

**TriagedEventRepositoryTests:**
- `AddAsync_WithValidEntity_PersistsToDatabase`
- `GetByIdAsync_WithExistingId_ReturnsEntity`
- `GetByIdAsync_WithNonExistentId_ReturnsNull`
- `GetRecentAsync_ReturnsOrderedByCreatedAtDescending`
- `GetRecentAsync_WithCount_LimitsResults`
- `GetByCorrelationIdAsync_ReturnsAllMatchingEvents`
- `GetByPartnerIdAsync_WithDateFilter_ReturnsFilteredResults`
- `UpdateAsync_ModifiesExistingRecord`
- Error cases: null entity, invalid GUID, connection failure (with retry)

**ResolutionTraceRepositoryTests:**
- Similar pattern to TriagedEventRepositoryTests
- Additional: `GetByAnomalyIdAsync_ReturnsAllAttemptsForAnomaly`
- Additional: Verify eager loading of ToolCallRecords

**ToolCallRecordRepositoryTests:**
- `GetByResolutionTraceIdAsync_ReturnsAllRecordsForTrace`
- `GetFailedCallsAsync_ReturnsOnlyFailedCalls`
- Ordering and pagination

**Dependencies:**
- xUnit, Moq, FluentAssertions
- In-memory EF Core database

**Key Code Points:**
- Use in-memory database for each test
- Dispose DbContext after each test
- Seed test data in SetUp
- Test both success and failure paths

---

### Task 17: Create Unit Tests for Retry Policy
**Priority:** HIGH  
**Estimated Effort:** 2-3 hours  
**Files to Create:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\tests\TrueCommerce.Api.Tests\Infrastructure\Resilience\RetryPolicyTests.cs`

**Test Cases:**
- `ExecuteAsync_WithSuccessOnFirstAttempt_DoesNotRetry`
- `ExecuteAsync_WithSuccessOnSecondAttempt_RetriesOnce`
- `ExecuteAsync_WithPermanentError_ThrowsAfterMaxRetries`
- `ExecuteAsync_WithTransientError_RetriesWithExponentialBackoff`
- `ExecuteAsync_WithCancellation_CancelsDuringWait`
- `Backoff_Calculation_Matches_ExpectedSequence` (100ms, 200ms, 400ms, 800ms, 1600ms)
- Jitter addition (optional but recommended)

**Dependencies:**
- xUnit, Moq

---

### Task 18: Create Tests for Service Persistence Operations
**Priority:** HIGH  
**Estimated Effort:** 3-4 hours  
**Files to Modify/Create:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\tests\TrueCommerce.Api.Tests\Services\TriageServiceTests.cs` (update)
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\tests\TrueCommerce.Api.Tests\Services\ResolutionServiceTests.cs` (update)

**Additional Test Cases for TriageService:**
- `TriageAsync_WithPersistenceFailure_StillReturnsResponse` (graceful degradation)
- `TriageAsync_WithPersistenceFailure_LogsError`
- `TriageAsync_WithConnectionTimeout_RetriesAndSucceeds`
- `TriageAsync_WithMaxRetriesExceeded_ReturnsResponseWithoutThrow`

**Additional Test Cases for ResolutionService:**
- `ResolveAsync_WithTraceInsertFailure_StillReturnsResponse`
- `ResolveAsync_WithPartialPersistenceFailure_TracksFailedOperations`
- `ResolveAsync_WithTransactionSupport_EitherAllSucceedOrAllRollback`

**Dependencies:**
- xUnit, Moq, FluentAssertions
- RetryPolicy mock/spy
- PersistenceFailureHandler mock

---

### Task 19: Create Integration Tests for Query Endpoints
**Priority:** MEDIUM  
**Estimated Effort:** 3-4 hours  
**Files to Create:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\tests\TrueCommerce.Api.Tests\Controllers\OperationalControllerQueryTests.cs`

**Test Cases:**
- `GetTriageHistory_WithValidRequest_Returns200AndList`
- `GetTriageHistory_WithPagination_ReturnsCorrectPage`
- `GetTriageHistory_WithDateFilter_ReturnsFilteredResults`
- `GetTriageHistoryById_WithExistingId_Returns200AndEntity`
- `GetTriageHistoryById_WithNonExistentId_Returns404`
- `GetResolutionHistory_WithValidRequest_Returns200AndList`
- `GetResolutionHistoryById_WithExistingId_IncludesToolCallRecords`
- `GetResolutionHistoryById_WithNonExistentId_Returns404`
- Error cases: invalid GUID format, invalid pagination parameters

**Dependencies:**
- xUnit, FluentAssertions
- WebApplicationFactory for in-memory test server
- Test database seeding

---

## Phase 6: Logging & Monitoring (Tasks 20-21)
**Goal:** Comprehensive logging and operational visibility

### Task 20: Add Structured Logging Throughout Persistence Layer
**Priority:** MEDIUM  
**Estimated Effort:** 2-3 hours  
**Files to Modify:**
- All services (EventsTriageService, AnomalyResolutionService)
- All repositories
- RetryPolicy
- PersistenceFailureHandler

**What to Implement:**
- Log each database operation start and end
- Include timing information
- Include entity counts and types
- Log retry attempts with delay information
- Log failures with full exception details
- Use semantic logging (structured log properties):
  - `OperationType`: "Insert", "Update", "Query", etc.
  - `EntityType`: "TriagedEvent", "ResolutionTrace", etc.
  - `EntityId`: Guid of entity
  - `Duration`: milliseconds
  - `RetryCount`: number of retries
  - `Success`: true/false
  - `CorrelationId`: for distributed tracing

**Key Code Points:**
- Use `ILogger.LogInformation()` for successful operations
- Use `ILogger.LogWarning()` for retry attempts
- Use `ILogger.LogError()` for failures
- Include correlation IDs for request tracing

---

### Task 21: Add Database Health Check Endpoint
**Priority:** MEDIUM  
**Estimated Effort:** 1-2 hours  
**Files to Modify:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Program.cs`
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Controllers\OperationalController.cs`

**What to Implement:**
- New endpoint: `GET /health/database`
- Returns:
  - Status: "Healthy" or "Unhealthy"
  - Connection string (redacted)
  - Last successful query time
  - Connection pool statistics
  - Retry statistics (total retries since startup)
  - Persistence failure count (since startup)
- Implement HealthCheckService

**Dependencies:**
- Retry policy and failure tracking

---

## Phase 7: Migrations & Database Updates (Task 22)
**Goal:** Deploy index and optimization changes to database

### Task 22: Create EF Core Migration for Indexes
**Priority:** HIGH  
**Estimated Effort:** 1 hour  
**Files to Create:**
- `C:\Users\SublimeNinjaUser\Desktop\TrueCommerce\Solution\src\TrueCommerce.Api\Infrastructure\Migrations\20260708_AddPerformanceIndexes.cs` (auto-generated)

**What to Implement:**
- Add migration for all database indexes defined in Task 8
- Verify migration up/down scripts are correct
- Test migration on local SQL Server
- Document any manual index maintenance operations needed

**Commands to Run:**
```bash
cd src/TrueCommerce.Api
dotnet ef migrations add AddPerformanceIndexes
dotnet ef database update
```

**Dependencies:**
- DbContext changes from Task 8

---

## Implementation Order & Dependencies

### Critical Path (Must Complete in Order):
1. **Task 1**: RetryPolicy (foundation for all persistence)
2. **Task 2**: DatabaseOperationLogger (enables monitoring)
3. **Task 3**: PersistenceFailureHandler (enables graceful degradation)
4. **Task 5**: Repository Interfaces (defines contracts)
5. **Task 6**: Repository Implementations (implements contracts)
6. **Task 11**: Update EventsTriageService (critical service)
7. **Task 12**: Update AnomalyResolutionService (critical service)

### Parallel Work (Can be done in parallel with critical path):
- **Tasks 8-9**: Database indexes and DI registration
- **Tasks 16-17**: Unit tests for core infrastructure
- **Tasks 20-21**: Logging infrastructure

### Follow-up Work (Can be deferred):
- **Tasks 7, 10**: Unit of Work, DTOs (nice to have)
- **Tasks 13-15**: Query endpoints and pagination
- **Tasks 18-19**: Integration tests
- **Task 22**: Index migration

---

## Testing Strategy

### Unit Test Coverage (Target: 90%+)
- RetryPolicy logic
- Repository CRUD operations
- PersistenceFailureHandler behavior
- Query filtering and pagination

### Integration Test Coverage (Target: 70%+)
- End-to-end service -> repository -> database flow
- Transaction behavior
- Query endpoint responses
- Error scenarios with retries

### Load Testing (Recommended)
- Test retry logic under load
- Test connection pool behavior
- Verify indexes are being used (query plans)

### Smoke Testing (Before Deployment)
- Deploy to test environment
- Run migration successfully
- Verify query endpoints return correct data
- Trigger persistence failures to verify graceful degradation

---

## Deployment Checklist

- [ ] All unit tests passing (90%+ coverage)
- [ ] All integration tests passing
- [ ] Database migration tested locally and on staging
- [ ] Retry policy tested with connection timeouts
- [ ] Graceful degradation tested (simulate database down)
- [ ] Query endpoints tested with actual data volume
- [ ] Index performance verified (query plans show index usage)
- [ ] Logging verified (check system log stream)
- [ ] Health check endpoint responding correctly
- [ ] Load testing completed successfully
- [ ] Code review completed
- [ ] Documentation updated

---

## Configuration & Settings

### Environment Variables Required
```
ConnectionStrings__DefaultConnection=Server=...;Database=TrueCommerce;...
DatabaseRetryPolicy__MaxRetries=5
DatabaseRetryPolicy__InitialDelayMs=100
DatabaseRetryPolicy__MaxDelayMs=1600
DatabaseOperationLogger__EnableDetailedLogging=false (default) or true
PersistenceFailureHandler__DeadLetterQueueEnabled=true
```

### appsettings.json Addition
```json
{
  "Database": {
    "RetryPolicy": {
      "MaxRetries": 5,
      "InitialDelayMs": 100,
      "BackoffMultiplier": 2.0,
      "MaxDelayMs": 1600
    },
    "QueryTimeout": 30000,
    "ConnectionPoolSize": 20
  }
}
```

---

## Risk Mitigation

### Risk 1: Breaking Changes in Service Signatures
**Mitigation:**
- Update services to maintain backward compatibility
- Services accept optional cancellation token
- Graceful degradation means API never fails

### Risk 2: Database Migration Downtime
**Mitigation:**
- Create indexes offline where possible
- Run migration in maintenance window
- Index creation on existing tables is non-blocking in SQL Server

### Risk 3: Retry Logic Causing Cascading Failures
**Mitigation:**
- Set reasonable retry limits (max 1.6s total)
- Circuit breaker pattern for persistent failures
- Graceful degradation means retries don't block API response

### Risk 4: Incomplete Data Persistence
**Mitigation:**
- Track failed operations in dead letter queue
- Allow partial success (some entities persisted, some not)
- Document retry semantics for each operation
- Provide admin API for manual retry/cleanup

---

## Success Metrics

### Performance Metrics
- Database operation latency: < 100ms (p95)
- Query endpoint latency: < 500ms (p95) for recent data
- Retry success rate: > 95% on transient failures

### Reliability Metrics
- Zero API 5xx errors due to database issues
- Zero lost TriagedEvent or ResolutionTrace data
- Graceful degradation test coverage: 100%

### Quality Metrics
- Code coverage: 90%+ for persistence layer
- All integration tests passing
- All indexes verified to be in use

---

## Documentation TODO

- [ ] Database schema documentation
- [ ] Repository interface documentation
- [ ] Query endpoint API documentation
- [ ] Retry policy configuration guide
- [ ] Troubleshooting guide for persistence failures
- [ ] Deployment procedure for migrations
- [ ] Dead letter queue inspection procedures
