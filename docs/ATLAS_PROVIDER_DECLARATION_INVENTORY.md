# Atlas Provider Declaration Inventory

**Checkpoint:** 2026-12-20  
**Status:** first bounded source inventory; not a complete ecosystem scan or live Atlas feed.

## Evidence rules

A provider declaration is metadata. It is not a typed implementation, host registration, semantic compatibility result, grant, invocation authorization, or proof that a consumer can use the capability.

Keep these states independent:

1. **declared** — an exact bundle descriptor declares a provider ID;
2. **registered** — a host-owned resolver maps the exact version-pinned declaration to a typed implementation;
3. **semantically verified** — domain-specific contract tests establish compatibility for the required semantics;
4. **authorized** — the host's current consumer-scoped policy permits the operation.

Unknown states remain unknown. A repository catalog of bundles is not automatically a provider resolver.

## Source-backed declarations

| Owner | Bundle | Bundle version | Provider ID | Provider contract version | Evidence |
|---|---:|---|---|---|---|
| `TrentBest/AnyApp` | 3101 | `1.0.0` | `workshop-moniker` | unversioned | [MonikerMicroBundle.cs](https://github.com/TrentBest/AnyApp/blob/a6530f988db579819651d1711ab3a2d91f1e14a6/MonikerMicroBundle.cs), blob `8553a9a102f4bfe9dcfa9ce4f141223c6bf7ecda` |
| `TrentBest/AnyApp` | 3201 | `1.0.0` | `workshop-forge` | unversioned | [ForgeMicroBundle.cs](https://github.com/TrentBest/AnyApp/blob/development/ForgeMicroBundle.cs), blob `5714f50cbce46988a46af21aa8fccb151d86ddb5`; source-map checkpoint `57e9d8363df7c5585a3a2775fe4b99fcee11360d` |
| `TrentBest/Workshop` | 2110 | `1.0.0` | `the-singularity-workshop` | unversioned | [TheSingularityWorkshopWorkshopMicroBundle.cs](https://github.com/TrentBest/Workshop/blob/4e370f91d7c49dedaba8e188b03ec6856477a34e/TheSingularityWorkshopWorkshopMicroBundle.cs), blob `211352bdce7df664756168e71aa688783783b9cb` |

All three declarations use the legacy one-argument `MicroBundleProvider(providerId)` constructor. They are discoverable but are not eligible for exact version-pinned typed resolution under MicroBundleDomain's development contract.

The AnyApp host catalog at the inspected development source revision `AnyAppMicroBundleCatalog.cs` (blob `89a51ed76ac363b0066789238fc58191ab1c2744`) registers bundle instances by bundle ID and supports bundle-ID/version lookup. It is a bundle catalog, not evidence of a provider resolver or consumer-to-provider grant policy. It includes Moniker, Moniker Wave Motion, Forge, Renderer, and an optional StoryBuilder authoring bundle.

## Owning contract boundary

MicroBundleDomain's source contract says:

- `MicroBundleDescriptor.Providers` carries opaque provider identifiers.
- Exact `MicroBundleProviderReference` identity pins owner bundle ID/version, provider ID, and provider contract version.
- `IMicroBundleProviderResolver` and consumer-scoped resolver interfaces are host-implemented seams.
- Consumer-scoped requester identity is derived by the host from the materialized bundle descriptor; the bundle cannot choose its requester.
- The host applies its consumer-to-provider grant policy. A successful typed lookup is not invocation-time authorization.
- Legacy unversioned declarations remain visible but are excluded from the exact version-pinned preparation catalogue.

Sources: [Provider Resolution Contract](https://github.com/TrentBest/TheSingularityWorkshop.MicroBundleDomain/blob/development/docs/PROVIDER_RESOLUTION_CONTRACT.md), blob `a0197c42a2245ce386e3d29bd02e36769fc3501`; [Typed Provider Contracts and Preparation](https://github.com/TrentBest/TheSingularityWorkshop.MicroBundleDomain/blob/development/docs/PROVIDER_PREPARATION.md), blob `9d70fbc72724dbfbb93777bef5429f1fff19bc30`.

## Registration and verification status

| Question | Current evidence | Atlas state |
|---|---|---|
| Are provider IDs declared? | Three declarations above. | **declared** |
| Are they exact version-pinned declarations? | All use the legacy unversioned constructor. | **no** |
| Does the AnyApp bundle catalog prove typed provider registration? | No; it resolves bundles by ID/version, not providers. | **unknown / not evidenced** |
| Is a consumer-scoped provider grant proven for these declarations? | No source-backed registration or grant evidence was located in this bounded inspection. | **unknown / not evidenced** |
| Is semantic compatibility proven? | No domain adapter/test evidence is linked to these declarations. | **unknown / not evidenced** |
| Is invocation authorized? | No. | **not established** |

A bounded code search for provider-resolution seams in AnyApp, FSM_COS, ServerApp, and MyVR did not surface an implementation. This is a reconnaissance result, not proof that no implementation exists elsewhere. Continue with exact source-tree inspection and host-owned tests before promoting any state.

### Legacy WebPage distinction

The global code search also found older `WebMicroBundleProvider` usages in `TrentBest/WebPage` (for example, `FsmForgeMicroBundle`, `ExploreExperienceMicroBundle`, and several UI/content bundles at source commit `e4c7e0349d67bedf9705cd15aa27b3a01af8630f`). These are a different legacy `TheSingularityWorkshop.SingularityHub` lifecycle/provider surface, not the `TheSingularityWorkshop.MicroBundleDomain.MicroBundleProvider` descriptor contract inventoried above. Do not combine their identifiers or infer compatibility. They may merit a separate migration/provenance inventory.

### Bounded legacy WebPage lifecycle inventory

A separate exact-commit inspection was performed for the older `TrentBest/WebPage` surface at commit `e4c7e0349d67bedf9705cd15aa27b3a01af8630f`. The following source files instantiate `WebMicroBundleProvider` through the legacy `TheSingularityWorkshop.SingularityHub` lifecycle:

| Legacy type | Exact source blob |
|---|---|
| `FsmForgeMicroBundle` | `3e98f1624334c5510a261113064c7ccd577bda90` |
| `ConferenceMicroBundle` | `fe52d03ec8c22be87a6103f41bc71cc87db2442c` |
| `UserMicroBundle` | `18679cc53a50650f9e0d3572f298ff7df3655af0` |
| `SoftwarePatternMicroBundle` (abstract base) | `42f3c2822f0fa19a465dbde0e013e3434dbfd116` |
| `SoftwarePatternsMicroBundle` | `eea61e502a5097a30a2b5f1cc299017312ae0ba5` |
| `SoftwarePatternGroupMicroBundle` (abstract base) | `3cc4971c21584bb879cf5a4464e1ad12f2b31429` |
| `SpatialNavigationMicroBundle` | `ced985b44990091d42f5cccc7176a035384f9b8c` |
| `ExploreExperienceMicroBundle` | `8e3fd3d8479437742d11c360bf07b43ff21ea6ef` |
| `PongMicroBundle` | `aff2d323125142d0dfe182aef5048aca8561be8f` |
| `PathfindingMicroBundle` | `2fac7c93478dbab5e66bea6d5078a04f66f99d87` |
| `SoftwarePatternsAnnotationMicroBundle` | `ac3b4dca1003081b6776b39782c713acb8e79cec` |

These files are useful migration/provenance evidence for the older Workshop experience architecture. They do **not** declare `TheSingularityWorkshop.MicroBundleDomain.MicroBundleProvider` IDs or exact `MicroBundleProviderReference` values. The legacy provider is an `IMicroBundleProvider` implementation that manifests FSM state into the old host surface; it must not be counted as a modern typed provider registration, nor merged into the three modern declarations above.

**Search boundary:** GitHub code-search reconnaissance used `MicroBundleProvider(`, `MicroBundleProvider`, `MicroBundleDescriptor(`, `providers: [new MicroBundleProvider`, `ProviderContractReference`, and `ResolveProvider` across the indexed TrentBest repositories. The modern descriptor-constructor results surfaced the three declarations already listed (AnyApp Moniker, AnyApp Forge, Workshop root bundle). This is a bounded indexed search plus exact-file inspection, not a guarantee of complete coverage of every repository, branch, generated file, or unindexed source. The older WebPage hits were inspected separately and classified by their distinct type namespace/lifecycle.

## Next slice

1. Expand the declaration inventory across domain-owned MicroBundles, preserving exact source commit/path/blob and bundle/provider versions.
2. Inspect actual composition hosts for resolver implementations and consumer-scoped grants.
3. Add registration observations only from host-owned executable code and tests.
4. Add semantic verification only from domain-specific compatibility tests.
5. Keep this inventory as evidence input; the live Atlas adapter and projection remain separate work.

No host loader, registry, resolver, grant policy, invocation path, NuGet publication, or sibling repository change is introduced by this inventory.
