using BenchmarkDotNet.Attributes;
using ProtoFlux.Core;
using ProtoFlux.Core.TestNodes;
using ProtoFlux.Runtimes.Execution;

using ProtoFlux.Runtimes.Execution.Nodes;

using ExecutionContext = ProtoFlux.Runtimes.Execution.ExecutionContext;

namespace ProtoFlux.Benchmark;

public class ParasiticWriteBenchmarks
{
    [Params(0, 1, 2, 3)]
    public int unusedNodeCount;

    [Params(2000000)]
    public int iterationCount;
    private ExecutionRuntime<ExecutionContext> runtime;
    private ExecutionContext context;

    // based on test case from: https://github.com/Yellow-Dog-Man/Resonite-Issues/issues/4175
    [GlobalSetup]
    public void GlobalSetup()
    {
        var group = new NodeGroup("Group");
        runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

        var startStep = runtime.AddNode<TestImpulseNode>();
        var testFor = runtime.AddNode<For>();
        var iterations = runtime.AddNode<ValueConstant<int>>();
        var value = runtime.AddNode<ValueConstant<int>>();
        var accumulator = runtime.AddNode<LocalValue<int>>();
        var usedAdd = runtime.AddNode<TestAddNodeInt>();
        var writeNode = runtime.AddNode<ValueWrite<int>>();

        startStep.Next.Target = testFor;

        iterations.Value = iterationCount;

        testFor.Count.Source = iterations;
        testFor.LoopIteration.Target = writeNode;

        writeNode.Variable.Target = accumulator;
        writeNode.Value.Source = usedAdd;

        value.Value = 123123;
        usedAdd.A.Source = value;

        for (int i = 0; i < unusedNodeCount; i++)
        {
            var unusedAdd1 = runtime.AddNode<TestAddNodeInt>();
            var unusedAdd2 = runtime.AddNode<TestAddNodeInt>();
            var unusedWrite = runtime.AddNode<ValueWrite<int>>();
            unusedAdd1.A.Source = usedAdd;
            unusedAdd2.A.Source = unusedAdd1;
            unusedWrite.Value.Source = unusedAdd2;
        }

        runtime.AddImpulseImport(startStep);

        runtime.Rebuild();
    }

    [IterationSetup]
    public void IterationSetup()
    {
        context = new ExecutionContext();
        runtime.BeginStackFrame(context);
    }

    [Benchmark]
    public void ProtoFluxIssue46_ParasiticWrites()
    {
        runtime.ExecuteImpulseImport(0, context);
    }

    [IterationCleanup]
    public void IterationCleanup()
    {
        runtime.EndStackFrame(context);
    }
}
