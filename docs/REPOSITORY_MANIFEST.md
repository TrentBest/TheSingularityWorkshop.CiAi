# Repository manifest v1

CiAi repositories may declare their repository-level composition in
`.ciai/repository.json`. The manifest is data, not executable workflow
instructions. It is parsed into the existing immutable
`CiAiRepositoryDefinition` builder model.

## Supported fields

The one pre-release schema is `ciai.repository.v1`. It includes:

- `schema`: must be `ciai.repository.v1`.
- `repository`: canonical `owner/repository` identity.
- `observerProfile`: optional built-in profile ID (`ciai-default`,
  `rawwar-contracts-v1`, or `anyapp-development-v1`).
- `badges`: provider-neutral badge declarations. Workflow-backed badges
  remain supported; other renderers can declare provider, renderer, output,
  alt text, evidence source, unknown-state, target URL, and image URL.
- `dependencies`: direct repository dependencies with optional capability
  labels.
- `extensions`: declarative extension IDs and versions.
- `relationships`: optional directed repository relationships with explicit
  source, target, artifact kind, and authority repository. Supported kinds:
  `ContentContribution`, `CanonicalContentConsumption`,
  `ExperienceValidation`, and `BuildDependency`.
- `adp`: optional bounded settings (`maximumRepairAttempts` and
  `requireHumanApprovalForWrites`). Omitted or null does not enable ADP.

Older v1 manifests may omit `relationships` and `adp`, and may use the
workflow-only badge fields. The parser preserves those inputs while the
canonical serializer writes the complete single v1 shape. Unknown properties,
duplicate JSON properties, unknown observer profiles, invalid identities,
self-dependencies, duplicate relationship IDs, and invalid ADP bounds are
rejected. The parser does not execute extension content or infer package
adoption.

CiAi's own `.ciai/repository.json` declares the raWWar/SURPS feedback edges.
Its `adp` value is intentionally null: the graph is enrolled, but durable
event delivery and authorized execution are not yet operational.

Schema: [ciai.repository.v1.schema.json](../schemas/ciai.repository.v1.schema.json).

## Version boundary

This is the only repository-manifest schema before the first official release.
The fluent builder can also express ordered fallback dependencies and
LLM-allocation declarations, but those richer declarations are not silently
flattened into the manifest. `ToJson()` rejects definitions it cannot
represent. Add those concepts to this same v1 shape while it remains
pre-release; a successor schema is not justified merely by adding fields.

## Observer profiles

Profiles describe expected workflow paths, artifact naming templates, and
test-result entry names. They are not evidence. Provider-observed run/job/
artifact metadata, exact source and checkout identities, workflow-definition
trust, and host authorization remain independent inputs to any evidence
verdict.

The manifest is therefore a composition declaration—not a release gate, CI
dispatch permission, LLM budget grant, or publication authorization.

## Automated validation

The repository solution includes the read-only validator:

```bash
dotnet run --project tools/CiAi.Repository -- --check-manifest
```

The command verifies the manifest schema, repository identity (when
`GITHUB_REPOSITORY` is available), and canonical deterministic JSON. It does
not write files or contact GitHub. The main contract workflow runs it after
the solution build.

Consumers can call
`.github/workflows/ciai-repository.yml` as a reusable workflow. Pin the
workflow reference itself and its required `ciai-ref` input to the same
reviewed, immutable 40-character CiAi commit SHA. The reusable workflow checks
out the consumer's exact event commit, validates the pin, and runs the
read-only manifest check. No consumer workflow has been migrated by adding
this reusable capability.
