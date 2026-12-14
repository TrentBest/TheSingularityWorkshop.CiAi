using TheSingularityWorkshop.CiAi;
using TheSingularityWorkshop.GrammarAi;

internal static class CiWorkflowGrammarContractTests
{
    public static int Run()
    {
        var passed=0;
        var plan=new CiWorkflowPlanDraft("TrentBest/TheSingularityWorkshop.CiAi","release-proof",new[]
        {
            Step("restore","Restore dependencies","restore","build-test",
                inputs:new[]{new CiWorkflowTypedValueDraft("repository","string"),new CiWorkflowTypedValueDraft("source_sha","commit_sha")}),
            Step("build","Build Release","build","build-test","restore",
                inputs:new[]{new CiWorkflowTypedValueDraft("source_sha","commit_sha")},
                outputs:new[]{new CiWorkflowTypedValueDraft("build_artifact","artifact")},
                capabilities:new[]{"read_source","execute_build"},sideEffects:new[]{"read_files","write_artifacts","spawn_process"},
                evidence:new[]{"build_log"},outcomes:new[]{"build_succeeded"}),
            Step("test","Run contract tests","test","build-test","build",
                inputs:new[]{new CiWorkflowTypedValueDraft("build_artifact","artifact")},
                outputs:new[]{new CiWorkflowTypedValueDraft("test_results","artifact")},
                capabilities:new[]{"execute_tests"},sideEffects:new[]{"spawn_process"},
                evidence:new[]{"test_results"},outcomes:new[]{"tests_passed"}),
            Step("package","Pack candidate","pack","package","test",
                inputs:new[]{new CiWorkflowTypedValueDraft("source_sha","commit_sha")},
                outputs:new[]{new CiWorkflowTypedValueDraft("package","artifact")},
                capabilities:new[]{"create_package"},sideEffects:new[]{"write_artifacts"},
                evidence:new[]{"package_metadata","provenance"},outcomes:new[]{"package_created","evidence_complete"})
        },new[]{"push","pull_request"});

        Check("workflow graph contains triggers, actions, typed values, capabilities, side effects, evidence and outcomes",()=>{
            Assert(CiWorkflowGrammarMap.GrammarAiRevision=="2582362ad233faeffe82c2de28d464efffb0cda4","GrammarAi pin mismatch");
            Assert(CiWorkflowGrammarMap.ProtocolAiRevision=="024ca3f2fac486d5aefa6f276c5203d5bdfe3bcf","ProtocolAi pin mismatch");
            var proposal=CiWorkflowGrammarMap.CreateProposal(plan);var graph=CiWorkflowGrammarMap.ValidateProposal(proposal);
            Assert(graph.Definition.Id==CiWorkflowGrammarMap.DefinitionId && graph.Definition.Version==1,"schema identity/version mismatch");
            Assert(proposal.WireVersion==GrammarStructureProposalCodec.CurrentWireVersion,"codec wire version mismatch");
            Assert(graph.Nodes.Count(n=>n.NodeDefinitionId==CiWorkflowGrammarMap.StepNodeId)==4,"step nodes missing");
            Assert(graph.Nodes.Count(n=>n.NodeDefinitionId==CiWorkflowGrammarMap.InputNodeId)==5,"input nodes missing");
            Assert(graph.Nodes.Count(n=>n.NodeDefinitionId==CiWorkflowGrammarMap.OutputNodeId)==3,"output nodes missing");
            var orderedStepIds=graph.GetRelationships(proposal.WorkflowInstanceId,CiWorkflowGrammarMap.WorkflowStepsSlotId)
                .Select(r=>r.ChildInstanceId).ToArray();
            Assert(orderedStepIds.SequenceEqual(plan.Steps.Select(s=>proposal.StepInstanceIds[s.Id])),"repeated workflow steps lost declaration order");
            Assert(graph.Relationships.Count(r=>r.SlotId==CiWorkflowGrammarMap.WorkflowTriggersSlotId)==2,"triggers missing");
            Assert(graph.Relationships.Count(r=>r.SlotId==CiWorkflowGrammarMap.StepCapabilitiesSlotId)==4,"capabilities missing");
            Assert(graph.Relationships.Count(r=>r.SlotId==CiWorkflowGrammarMap.StepSideEffectsSlotId)==5,"side effects missing");
            Assert(graph.Relationships.Count(r=>r.SlotId==CiWorkflowGrammarMap.StepEvidenceRolesSlotId)==4,"evidence roles missing");
            Assert(graph.Relationships.Count(r=>r.SlotId==CiWorkflowGrammarMap.StepOutcomeRolesSlotId)==4,"outcome roles missing");
            Assert(graph.Relationships.Count(r=>r.SlotId==CiWorkflowGrammarMap.StepConditionSlotId)==4,"typed step conditions missing");
        });
        Check("all dependency conditions use stable ProtocolAi category/member identities",()=>{
            var conditions=new[]{CiWorkflowStepCondition.Always,CiWorkflowStepCondition.AnyDependencyFailed,
                CiWorkflowStepCondition.AllDependenciesCompleted,CiWorkflowStepCondition.AllDependenciesSucceeded};
            var conditioned=plan with{Steps=plan.Steps.Select((step,index)=>step with{Condition=conditions[index]}).ToArray()};
            var graph=CiWorkflowGrammarMap.ValidateProposal(CiWorkflowGrammarMap.CreateProposal(conditioned));
            var ids=graph.Relationships.Where(r=>r.SlotId==CiWorkflowGrammarMap.StepConditionSlotId)
                .Select(r=>r.ExternalReference!.Value.SymbolId).ToArray();
            Assert(ids.SequenceEqual(new ulong[]{2,3,4,1}),"condition symbols were not mapped to stable category members");
        });
        Check("V1 encoding is deterministic and round-trips against the exact definition",()=>{
            var first=CiWorkflowGrammarMap.CreateProposal(plan);var second=CiWorkflowGrammarMap.CreateProposal(plan);
            Assert(first.Json==second.Json,"proposal encoding is nondeterministic");
            var graph=CiWorkflowGrammarMap.ValidateProposal(first.Json);
            Assert(GrammarStructureProposalCodec.Serialize(graph)==first.Json,"round trip differs");
            Assert(CiWorkflowGrammarMap.ValidateProposal(first).Relationships.Count==graph.Relationships.Count,"envelope mismatch");
        });
        Check("request exposure snapshots reject disabled members",()=>{
            var restricted=CiWorkflowVocabularyCatalog.CreateSnapshot(exposedMembers:new Dictionary<ulong,IReadOnlyCollection<ulong>>
            {[CiWorkflowVocabularyCatalog.TriggerCategoryId]=Array.Empty<ulong>()});
            var json=CiWorkflowGrammarMap.CreateProposal(plan).Json;
            Throws<ArgumentException>(()=>CiWorkflowGrammarMap.ValidateProposal(json,restricted));
            Assert(restricted.Digest!=CiWorkflowVocabularyCatalog.CreateSnapshot().Digest,"snapshot digest ignored exposure");
            Assert(!restricted.Describe().Contains("[1] push",StringComparison.Ordinal),"disabled member leaked into model-facing catalog");
            Assert(restricted.Resolve(new GrammarProtocolReference(CiWorkflowVocabularyCatalog.TriggerCategoryId,1))==GrammarExternalReferenceStatus.NotExposed,"disabled member was not distinguished");
            Assert(restricted.Resolve(new GrammarProtocolReference(CiWorkflowVocabularyCatalog.TriggerCategoryId,999))==GrammarExternalReferenceStatus.UnknownSymbol,"unknown member was not distinguished");
            Assert(restricted.Resolve(new GrammarProtocolReference(0xdeadUL,1))==GrammarExternalReferenceStatus.UnknownProtocol,"unknown category was not distinguished");
            Assert(CiWorkflowVocabularyCatalog.CreateSnapshot().Describe().Contains("[1] push",StringComparison.Ordinal),"enabled member missing from model-facing catalog");
        });
        Check("GrammarAi rejects an external reference from the wrong category",()=>{
            var json=CiWorkflowGrammarMap.CreateProposal(plan).Json;
            var wrong=json.Replace($"[1,{CiWorkflowGrammarMap.WorkflowTriggersSlotId},1,{CiWorkflowVocabularyCatalog.TriggerCategoryId},1]",
                $"[1,{CiWorkflowGrammarMap.WorkflowTriggersSlotId},1,{CiWorkflowVocabularyCatalog.ActionCategoryId},1]",StringComparison.Ordinal);
            Assert(wrong!=json,"test failed to locate trigger reference");
            Throws<ArgumentException>(()=>CiWorkflowGrammarMap.ValidateProposal(wrong));
        });
        Check("stale schema, unknown wire version, malformed and oversized proposals fail closed",()=>{
            var json=CiWorkflowGrammarMap.CreateProposal(plan).Json;
            Throws<ArgumentException>(()=>CiWorkflowGrammarMap.ValidateProposal(json.Replace($"\"gv\":{CiWorkflowGrammarMap.SchemaVersion}","\"gv\":99",StringComparison.Ordinal)));
            Throws<ArgumentException>(()=>CiWorkflowGrammarMap.ValidateProposal(json.Replace($"\"v\":{GrammarStructureProposalCodec.CurrentWireVersion}","\"v\":99",StringComparison.Ordinal)));
            Throws<ArgumentException>(()=>CiWorkflowGrammarMap.ValidateProposal("{not-json"));
            Throws<ArgumentException>(()=>CiWorkflowGrammarMap.ValidateProposal(new string('x',GrammarLimits.MaxProposalCharacters+1)));
        });
        Check("untrusted graphs cannot orphan steps or declare dependency cycles",()=>{
            var proposal=CiWorkflowGrammarMap.CreateProposal(plan);
            var orphan=proposal.Json.Replace("[1,101,0,2]","[1,101,0,3]",StringComparison.Ordinal);
            Assert(orphan!=proposal.Json,"orphan-step mutation was not applied");
            Throws<ArgumentException>(()=>CiWorkflowGrammarMap.ValidateProposal(proposal with{Json=orphan}));
            var cycle=proposal.Json.Replace("[3,102,0,2]","[3,102,0,3]",StringComparison.Ordinal);
            Assert(cycle!=proposal.Json,"cycle mutation was not applied");
            Throws<ArgumentException>(()=>CiWorkflowGrammarMap.ValidateProposal(proposal with{Json=cycle}));
        });
        Check("plans without triggers or typed step actions cannot be mapped",()=>{
            Throws<ArgumentException>(()=>CiWorkflowGrammarMap.CreateProposal(plan with{Triggers=Array.Empty<string>()}));
            Throws<ArgumentException>(()=>CiWorkflowGrammarMap.CreateProposal(plan with{Steps=plan.Steps.Select(s=>s with{ActionId=null}).ToArray()}));
        });
        return passed;
        void Check(string name,Action action){action();passed++;Console.WriteLine("PASS "+name);}
        static CiWorkflowPlanStepDraft Step(string id,string name,string action,string domain,string dependency="",
            IReadOnlyList<CiWorkflowTypedValueDraft>? inputs=null,IReadOnlyList<CiWorkflowTypedValueDraft>? outputs=null,
            IReadOnlyList<string>? capabilities=null,IReadOnlyList<string>? sideEffects=null,
            IReadOnlyList<string>? evidence=null,IReadOnlyList<string>? outcomes=null)=>
            new(id,name,domain,Array.AsReadOnly(string.IsNullOrEmpty(dependency)?Array.Empty<string>():new[]{dependency}),
                CiWorkflowStepCondition.AllDependenciesSucceeded,action,inputs,outputs,capabilities,sideEffects,evidence,outcomes);
        static void Assert(bool value,string message){if(!value)throw new InvalidOperationException(message);}
        static void Throws<T>(Action action)where T:Exception{try{action();}catch(T){return;}throw new InvalidOperationException("Expected "+typeof(T).Name);}
    }
}
