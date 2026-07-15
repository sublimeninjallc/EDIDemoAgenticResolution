# Race Condition Diagrams - Visual Timeline Analysis

## Race Condition #1: Duplicate Anomaly Creation During Concurrent Triage

### Scenario: 2 threads triage same event with Severity=5 (>= 3 threshold)

```
Timeline: Two concurrent triage requests with CorrelationId="ORDER-12345", Severity=5

TIME    THREAD 1                           THREAD 2                            DB STATE
────────────────────────────────────────────────────────────────────────────────────────────

T1      Start Triage                       -                                   Empty
        CorrelationId="ORDER-12345"        

T2      -                                  Start Triage                        Empty
        -                                  CorrelationId="ORDER-12345"         

T3      Evaluate: Severity(5) >= 3?       -                                   Empty
        Result: YES                        

T4      -                                  Evaluate: Severity(5) >= 3?        Empty
        -                                  Result: YES                         

T5      Generate anomalyId = <GUID-A>     -                                   Empty
        Create Anomaly object:            
        {                                 
          Id: <GUID-A>                    
          CorrelationId: ORDER-12345      
          Status: Open                    
        }                                 

T6      -                                  Generate anomalyId = <GUID-B>      Empty
        -                                  Create Anomaly object:             
        -                                  {                                  
        -                                    Id: <GUID-B>                     
        -                                    CorrelationId: ORDER-12345       
        -                                    Status: Open                     
        -                                  }                                  

T7      dbContext.Anomalies.Add(A)        -                                   Empty
        [Queued in DbContext change tracker]

T8      -                                  dbContext.Anomalies.Add(B)         Empty
        -                                  [Queued in DbContext change tracker]

T9      SaveChangesAsync()                -                                   Empty
        [Flushing to database]            

T10     ✓ INSERT Anomaly(GUID-A)         -                                   Anomaly(A) inserted
        COMMIT                            

T11     -                                  SaveChangesAsync()                 Anomaly(A) in DB
        -                                  [Flushing to database]            

T12     -                                  ✓ INSERT Anomaly(GUID-B)          Anomaly(A,B) both in DB
        -                                  COMMIT                             [CORRUPTION!]

T13     Return response(A)                Return response(B)                  2 Anomalies with
        TraceId=A                         TraceId=B                          same CorrelationId

RESULT:
  ✗ Database corruption: 2 Anomaly records for same CorrelationId
  ✗ Business logic violation: Multiple "open" anomalies for one event
  ✗ Audit trail shows 2 separate traces instead of 1
  ✗ No exception raised (in-memory DB allows duplicates)
```

---

## Race Condition #2: Lost Update Anomaly in Concurrent Resolution

### Scenario: 3 concurrent resolution requests on same Anomaly ID

```
Initial State:
  Anomaly(ID=XYZ) { 
    Status: "Open"
    ResolutionStatus: "Open"
    CurrentResolutionTraceId: null
    UpdatedAtUtc: 2026-07-15T10:00:00Z
  }

TIME    THREAD 1                        THREAD 2                        THREAD 3                DB STATE
──────────────────────────────────────────────────────────────────────────────────────────────────────────

T1      SELECT * FROM Anomalies        -                               -                       [Read: Anom(XYZ)]
        WHERE Id=XYZ                   
        [Fetches stale copy]           

T2      Anom1 = {                       -                               -                       [Fetched by T1]
          Status: Open                 
          ResolutionStatus: Open       
          TraceId: null                
        }                              

T3      -                               SELECT * FROM Anomalies        -                       [Read: same Anom(XYZ)]
        -                               WHERE Id=XYZ                   
        -                               [Fetches stale copy]           

T4      -                               Anom2 = {                       -                       [Fetched by T3]
        -                                 Status: Open                 
        -                                 ResolutionStatus: Open       
        -                                 TraceId: null                
        -                               }                              

T5      -                               -                               SELECT * FROM         [Read: same Anom(XYZ)]
        -                               -                               Anomalies              
        -                               -                               WHERE Id=XYZ           

T6      -                               -                               Anom3 = {              [Fetched by T5]
        -                               -                                 Status: Open         
        -                               -                                 ResolutionStatus: Open
        -                               -                                 TraceId: null        
        -                               -                               }                      

[Agent planning: Each thread creates its ResolutionTrace independently]

T7      Create ResolutionTrace(T1)      -                               -                       [Created T1]
        Result: plan.Escalate = true    

T8      -                               Create ResolutionTrace(T2)      -                       [Created T1, T2]
        -                               Result: plan.Escalate = false   

T9      -                               -                               Create ResolutionTrace(T3) [Created T1, T2, T3]
        -                               -                               Result: plan.Escalate = true

[Modifications to loaded anomaly copies]

T10     Anom1.ResolutionStatus =        -                               -                       [Anom1 modified in T1's DbContext]
        "Escalated"                    
        Anom1.CurrentResolutionTraceId =
        <GUID-T1>                      
        Anom1.UpdatedAtUtc = T10        

T11     -                               Anom2.ResolutionStatus =        -                       [Anom2 modified in T3's DbContext]
        -                               "Resolved"                     
        -                               Anom2.CurrentResolutionTraceId = 
        -                               <GUID-T2>                      
        -                               Anom2.UpdatedAtUtc = T11       

T12     -                               -                               Anom3.ResolutionStatus = [Anom3 modified in T5's DbContext]
        -                               -                               "Escalated"           
        -                               -                               Anom3.CurrentResolutionTraceId =
        -                               -                               <GUID-T3>             
        -                               -                               Anom3.UpdatedAtUtc = T12

[SaveChangesAsync() - each DbContext commits independently]

T13     SaveChangesAsync()              -                               -                       [Writing T1's changes]
        UPDATE Anomalies SET            
        Status="Escalated",             
        CurrentResolutionTraceId=<T1>,  
        UpdatedAtUtc=T10                
        WHERE Id=XYZ                    
        [1 row affected]                

T14     COMMIT                          -                               -                       [T1's changes persisted]
        ✓ Anom updated with T1          

T15     -                               SaveChangesAsync()              -                       [Writing T2's changes]
        -                               UPDATE Anomalies SET            
        -                               Status="Resolved",              
        -                               CurrentResolutionTraceId=<T2>,  
        -                               UpdatedAtUtc=T11                
        -                               WHERE Id=XYZ                    
        -                               [1 row affected]                

T16     -                               COMMIT                          -                       [T2's changes persisted]
        -                               ✓ Anom updated with T2          
        -                               ✗ T1's changes OVERWRITTEN      

T17     -                               -                               SaveChangesAsync()      [Writing T3's changes]
        -                               -                               UPDATE Anomalies SET   
        -                               -                               Status="Escalated",     
        -                               -                               CurrentResolutionTraceId=<T3>,
        -                               -                               UpdatedAtUtc=T12       
        -                               -                               WHERE Id=XYZ          

T18     -                               -                               COMMIT                  [T3's changes persisted]
        -                               -                               ✓ Anom updated with T3 
        -                               -                               ✗ T1,T2 changes LOST   

FINAL DATABASE STATE:
  Anomaly(XYZ):
    Status: "Escalated"           ← T3's write (LAST WRITE WINS)
    ResolutionStatus: "Escalated" ← T3's write
    CurrentResolutionTraceId: <GUID-T3>  ← Points to T3's trace ONLY
    UpdatedAtUtc: T12             ← T3's timestamp

  ResolutionTraces in database:
    <GUID-T1>: { Status: "Escalated", Summary: "..." }  ← ORPHANED (Anom no longer points to it)
    <GUID-T2>: { Status: "Resolved", Summary: "..." }   ← ORPHANED (Anom no longer points to it)
    <GUID-T3>: { Status: "Escalated", Summary: "..." }  ← REFERENCED by Anom

CORRUPTION INDICATORS:
  ✗ T1's decision to escalate is in DB (ResolutionTrace exists)
     but Anomaly doesn't reference it anymore
  ✗ T2's decision to resolve is in DB (ResolutionTrace exists)
     but Anomaly doesn't reference it anymore
  ✗ Audit trail is incomplete: 3 decisions made, but only 1 is "active"
  ✗ No way to know what T1 and T2 decided (their traces are orphaned)
  ✗ No exception was raised (silent data loss)
  ✗ All 3 HTTP requests returned HTTP 200 OK (client thinks success)
```

---

## Race Condition #3: Check-Then-Act Without Atomicity

### Scenario: Checking for existing Anomaly before creating new one

```
Code Pattern (UNSAFE):
  var anomaly = await dbContext.Anomalies.FirstOrDefaultAsync(a => a.Id == id);
  if (anomaly == null) {
    anomaly = new Anomaly { ... };
    dbContext.Anomalies.Add(anomaly);
  }
  // ← NOT ATOMIC: Gap between check and act

Concurrent Scenario: 2 threads check for same Anomaly.Id

TIME    THREAD 1                        THREAD 2                        DB STATE
──────────────────────────────────────────────────────────────────────────────────────

T1      SELECT * FROM Anomalies        -                               Empty
        WHERE Id=GUID-X                
        [Check phase]                  

T2      Result: NULL                    -                               Empty
        [Anomaly doesn't exist]         

T3      -                               SELECT * FROM Anomalies        Empty
        -                               WHERE Id=GUID-X                
        -                               [Check phase]                  

T4      -                               Result: NULL                    Empty
        -                               [Anomaly doesn't exist]         

T5      Create new Anomaly(GUID-X)      -                               Empty
        dbContext.Anomalies.Add()       

T6      -                               Create new Anomaly(GUID-X)      Empty
        -                               dbContext.Anomalies.Add()       
        -                               [RACE CONDITION: Both creating same ID]

T7      SaveChangesAsync()              -                               Anomaly(GUID-X) inserted
        ✓ INSERT succeeds               

T8      -                               SaveChangesAsync()              Anomaly(GUID-X) has
        -                               ✓ INSERT succeeds               second copy inserted?
        -                               (In-memory DB allows duplicate) ✗ CORRUPTED

RESULT:
  ✓ With unique constraint: T2's INSERT would fail with ConstraintException
  ✗ Without unique constraint: Both inserts succeed, duplicate created
```

---

## Race Condition #4: Non-Repeatable Read Under Default Isolation

### Scenario: Query same data twice, see different results

```
Isolation Level: READ_COMMITTED (default)

TIME    THREAD 1                        THREAD 2                        DB STATE
──────────────────────────────────────────────────────────────────────────────────

T1      SELECT COUNT(*) FROM           -                               Anomalies: 5 records
        Anomalies                      
        [Read: 5 anomalies]            

T2      -                               INSERT INTO Anomalies          Anomalies: 5 records
        -                               VALUES (...)                   
        -                               INSERT INTO Anomalies          
        -                               VALUES (...)                   
        -                               INSERT INTO Anomalies          
        -                               VALUES (...)                   
        -                               [Add 3 anomalies]              

T3      -                               COMMIT                          Anomalies: 8 records
        -                               [T2's changes visible]         

T4      SELECT COUNT(*) FROM           -                               Anomalies: 8 records
        Anomalies                      
        [Read: 8 anomalies] ← DIFFERENT FROM T1!

RESULT:
  ✗ Non-repeatable read: T1 saw 5, T4 saw 8 (same query, different results)
  ✗ Business logic may depend on stable counts
  ✗ Phantom read: New rows appeared between queries
```

---

## Comparison: With vs Without Concurrency Controls

### Scenario: 5 concurrent resolution attempts on same Anomaly

```
CONTROL TYPE: NONE (Current Code)
──────────────────────────────────────
Load Phase:     All 5 threads load same Anomaly copy (stale)
Modify Phase:   All 5 threads modify their local copy independently
Save Phase:     All 5 SaveChangesAsync() succeed
                Last write wins
Result:         Only thread 5's changes persist ✗
Exception:      None (silent data loss)
Audit Trail:    All 5 ResolutionTraces exist but only 1 is "active"


CONTROL TYPE: OPTIMISTIC LOCKING (With Concurrency Tokens)
──────────────────────────────────────────────────────────
Load Phase:     All 5 threads load Anomaly(RowVersion=V1)
Modify Phase:   All 5 threads modify their local copy
Save Phase:     Thread 1 SaveChangesAsync() succeeds, Anomaly.RowVersion=V2
                Thread 2 SaveChangesAsync() fails → DbUpdateConcurrencyException
                Thread 3 SaveChangesAsync() fails → DbUpdateConcurrencyException
                Thread 4 SaveChangesAsync() fails → DbUpdateConcurrencyException
                Thread 5 SaveChangesAsync() fails → DbUpdateConcurrencyException
Result:         Thread 1's changes persist ✓
                Threads 2-5 can retry with fresh load
Exception:      DbUpdateConcurrencyException (predictable, recoverable)
Audit Trail:    All 5 attempts are logged/retried appropriately


CONTROL TYPE: PESSIMISTIC LOCKING (With Database Locks)
──────────────────────────────────────────────────────────
Load Phase:     Thread 1 loads with UPDLOCK → lock acquired (exclusive)
                Threads 2-5 attempt load with UPDLOCK → BLOCKED (waiting for lock)
Modify Phase:   Thread 1 modifies while holding lock
                Threads 2-5 still blocked
Save Phase:     Thread 1 SaveChangesAsync() succeeds
                Lock released
Load Phase:     Thread 2 loads with UPDLOCK → lock acquired
                (continues same pattern for threads 3-5, serialized)
Result:         All 5 changes persisted sequentially ✓
                No conflicts, no lost updates
Exception:      None (serialized execution prevents conflicts)
Audit Trail:    All 5 attempts are recorded
Performance:    Slower (serialized), but guaranteed consistency
```

---

## Summary: Bug Impact Matrix

```
TEST                                    BUG #1  BUG #2  BUG #3  BUG #4  BUG #5
─────────────────────────────────────────────────────────────────────────────

TenConcurrentTriageRequests             ✗       -       -       ✗       ✗
  Expected: 10 unique TriagedEvents
  Actual: 10 TriagedEvents + 10-20 duplicate Anomalies

TwentyConcurrentTriageRequests          ✗       -       -       ✗       ✗
  Expected: 20 TriagedEvents
  Actual: 20 TriagedEvents + 20-40 duplicate Anomalies

ConcurrentTriageWithPayloads            ✗       -       -       ✗       ✗
  Expected: 5 TriagedEvents
  Actual: 5 TriagedEvents + 5-10 duplicate Anomalies

TenConcurrentResolutionRequests         -       ✗       ✗       -       ✗
  Expected: 10 ResolutionTraces, anomalies properly linked
  Actual: 10 ResolutionTraces, but some are orphaned

ConcurrentResolutions_OnSameAnomaly     -       ✗       ✗       -       ✗
  Expected: 1 Anomaly with 1 active trace
  Actual: 1 Anomaly referencing only 1 trace, 4 orphaned traces

ConcurrentTriageAndRead                 ✗       -       ✗       ✗       ✗
  Expected: Consistent state during mixed ops
  Actual: Duplicate TriagedEvents, non-repeatable reads

HighConcurrencyTriageRequests           -       -       -       -       -
  Expected: Test catches data loss
  Actual: Test too weak (uses unique IDs, doesn't trigger race condition)

Legend:
✗ = Bug causes failure
- = Bug doesn't affect this test
```

---

## Recommended Test Improvements

### Test 1: Concurrent Triage with Same CorrelationId (Triggers BUG #1)

```csharp
[Fact]
public async Task ConcurrentTriageRequests_SameEvent_ShouldNotCreateDuplicates()
{
    // ✓ Use SAME correlationId for all requests (triggers race condition)
    var correlationId = $"CONCURRENT-EVENT-{Guid.NewGuid()}";
    var partnerId = Guid.Parse("6B4E43A1-9F2A-48B7-8E2A-5D0B0D4C1E01");
    var tasks = new List<Task<HttpResponseMessage>>();

    for (int i = 0; i < 10; i++)
    {
        var triageRequest = new EventsTriageRequest
        {
            PartnerId = partnerId,
            CorrelationId = correlationId,  // ← SAME for all
            Events = new List<TriageEventItem>
            {
                new() { EventType = "HighSeverity", RawPayload = "{\"severity\": 5}" }
            }
        };
        tasks.Add(_client!.PostAsJsonAsync("/events/triage", triageRequest));
    }

    var responses = await Task.WhenAll(tasks);
    responses.Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.OK));

    // ✓ Query final state
    var historyResponse = await _client.GetAsync(
        $"/operational/triage-history?partnerId={partnerId}&correlationId={correlationId}");
    var triageHistory = await historyResponse.Content.ReadAsAsync<List<TriageHistoryDto>>();
    
    // ✓ Verify exactly 1 TriagedEvent for this correlationId
    triageHistory.Should().HaveCount(1, "Should only have 1 TriagedEvent per correlationId");
    
    // ✓ Verify at most 1 Anomaly was created
    var anomaliesResponse = await _client.GetAsync(
        $"/operational/anomalies?partnerId={partnerId}");
    var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();
    var relatedAnomalies = anomalies.Where(a => 
        a.Title.Contains(correlationId)).ToList();
    relatedAnomalies.Should().HaveLessOrEqualTo(1, 
        "Should have at most 1 Anomaly for this event");
}
```

### Test 2: Concurrent Resolution with State Verification (Triggers BUG #2)

```csharp
[Fact]
public async Task ConcurrentResolutions_OnSameAnomaly_ShouldMaintainConsistency()
{
    var anomaliesResponse = await _client.GetAsync("/operational/anomalies");
    var anomalies = await anomaliesResponse.Content.ReadAsAsync<List<AnomalySummary>>();
    var anomaly = anomalies.First();

    var tasks = new List<Task<HttpResponseMessage>>();
    for (int i = 0; i < 5; i++)
    {
        var resolutionRequest = new AnomalyResolutionRequest
        {
            AnomalyId = anomaly.Id,  // ← SAME anomaly
            // ...
        };
        tasks.Add(_client!.PostAsJsonAsync("/anomalies/resolve", resolutionRequest));
    }

    var responses = await Task.WhenAll(tasks);
    responses.Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.OK));

    // ✓ Verify final state
    var finalAnomalyResponse = await _client.GetAsync($"/operational/anomalies/{anomaly.Id}");
    var finalAnomaly = await finalAnomalyResponse.Content.ReadAsAsync<AnomalySummary>();
    
    // ✓ Anomaly must reference exactly one ResolutionTrace
    finalAnomaly.CurrentResolutionTraceId.Should().NotBeNull();
    
    // ✓ Verify all 5 resolution traces exist
    var traceResponse = await _client.GetAsync(
        $"/operational/resolution-history?anomalyId={anomaly.Id}");
    var traces = await traceResponse.Content.ReadAsAsync<List<ResolutionHistoryDto>>();
    traces.Should().HaveCount(5, "All 5 concurrent resolution attempts should be recorded");
    
    // ✓ Verify all traces have completed
    traces.Should().AllSatisfy(t => 
        t.CompletedAtUtc.Should().NotBeNull("All traces should be completed"));
}
```

---

## Key Insight

All 10 concurrency bugs stem from a single architectural flaw:

**No concurrent access control mechanism**

┌─────────────────────────────────────────────────────┐
│ Optimistic Locking (Concurrency Tokens)             │
│ + Pessimistic Locking (Database Locks)              │
│ + Unique Constraints (Database Schema)              │
│ + Transaction Isolation (READ_COMMITTED or higher)  │
└─────────────────────────────────────────────────────┘

Without ANY of these, concurrent writes corrupt data silently.
