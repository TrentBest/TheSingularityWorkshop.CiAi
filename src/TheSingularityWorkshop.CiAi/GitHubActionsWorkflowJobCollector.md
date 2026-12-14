# GitHubActionsWorkflowJobCollector

**Owner:** The Singularity Workshop  
**Purpose:** Collect read-only job and step outcomes for one exact GitHub Actions run attempt.

## Contract

- Uses the attempt-specific GitHub Actions jobs endpoint; retries are never blended implicitly.
- Preserves job IDs, run ID, attempt, names, raw status/conclusion, evidence URL, ordered step facts, and the provider's optional start/completion timestamps.
- Validates any returned run ID and attempt against the requested values and validates each job URL against the canonical repository and job ID.
- Bounds pagination to 1–10 pages and 1–100 jobs per page; `IsTruncated` explicitly signals incomplete discovery.
- Does not reinterpret skipped steps as successful or map workflow/job names to release categories. Those are report-layer decisions.
- Performs HTTP GET only. It does not dispatch or rerun workflows, write checks, modify refs, or publish packages.

### Provider timestamp anomaly

`CiWorkflowJobObservation.StartedAt` and `CompletedAt` preserve the raw provider timestamps. Missing values remain null; the collector does not synthesize or normalize them.

GitHub can report a completed job with `conclusion=skipped` whose completion timestamp is earlier than its start timestamp. The collector preserves both original values and sets `HasTimestampOrderAnomaly=true` for that exact provider shape. Consumers must not calculate or display a duration from an anomalous pair.

An inverted timestamp pair remains invalid for jobs with any other conclusion (including success, failure, cancellation, or timeout). This narrow exception preserves an intentionally skipped optional/manual job as observable provider evidence; it does not relax run identity, attempt, job URL, required-workflow, completeness, or success validation.

## UML / Use case

```mermaid
classDiagram
    class GitHubActionsWorkflowJobCollector {
        +GetJobsForAttemptAsync(repository, runId, runAttempt, maxPages, perPage)
    }
    class CiWorkflowJobCollection {
        +Repository
        +RunId
        +RunAttempt
        +Jobs
        +PagesRead
        +TotalCount
        +IsTruncated
    }
    class CiWorkflowJobObservation {
        +JobId
        +RunId
        +RunAttempt
        +Status
        +Conclusion
        +EvidenceUrl
        +StartedAt
        +CompletedAt
        +HasTimestampOrderAnomaly
        +Steps
    }
    class CiWorkflowStepObservation {
        +Number
        +Name
        +Status
        +Conclusion
        +CompletedAt
    }
    GitHubActionsWorkflowJobCollector --> CiWorkflowJobCollection : returns
    CiWorkflowJobCollection o-- CiWorkflowJobObservation
    CiWorkflowJobObservation o-- CiWorkflowStepObservation
```

**Use case:** Given a workflow run ID and an explicit attempt number discovered by the workflow-run collector, retrieve that attempt's jobs and step diagnostics. Keep raw provider facts intact for a deterministic report layer; expose anomalous skipped-job timing without treating it as elapsed time.
