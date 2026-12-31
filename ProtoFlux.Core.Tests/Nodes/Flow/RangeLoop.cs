using ProtoFlux.Runtimes.Execution;
using ProtoFlux.Runtimes.Execution.Nodes;
using ExecutionContext = ProtoFlux.Runtimes.Execution.ExecutionContext;
using ProtoFlux.Core.TestNodes;

namespace ProtoFlux.Core.Tests
{
    [TestClass]
    public class RangeLoopTests
    {
        [TestMethod]
        public void BasicOperation()
        {
            var sequence = new List<int>();

            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var startStep = runtime.AddNode<TestImpulseNode>();
            var testRL = runtime.AddNode<RangeLoopInt>();
            var start = runtime.AddNode<ValueConstant<int>>();
            var endval = runtime.AddNode<ValueConstant<int>>();
            var step = runtime.AddNode<ValueConstant<int>>();

            var eval = runtime.AddNode<TestEvaluateValueOnImpulseNode<int>>();
            var loopStart = runtime.AddNode<TestImpulseNode>();
            var loopEnd = runtime.AddNode<TestImpulseNode>();

            loopStart.OnTriggered += () => sequence.Add(-1);
            loopEnd.OnTriggered += () => sequence.Add(-2);
            eval.OnTriggered += value => sequence.Add(value);

            startStep.Next.Target = testRL;

            testRL.Start.Source = start;
            testRL.End.Source = endval;
            testRL.StepSize.Source = step;

            testRL.LoopStart.Target = loopStart;
            testRL.LoopEnd.Target = loopEnd;
            testRL.LoopIteration.Target = eval;

            eval.Value.Source = testRL.Current;

            runtime.AddImpulseImport(startStep);

            runtime.Rebuild();

            var context = new ExecutionContext();

            runtime.BeginStackFrame(context);

            // test forward direction
            int idx = 0;

            start.Value = 5;
            endval.Value = 16;
            step.Value = 3;
            runtime.ExecuteImpulseImport(0, context);

            Assert.AreEqual(2 + 4, sequence.Count);

            Assert.AreEqual(-1, sequence[idx++], "Forwards Loop Start");

            for (int i = 5; i <= 16; i += 3)
                Assert.AreEqual(i, sequence[idx++], "Forwards Loop Iteration");

            Assert.AreEqual(-2, sequence[idx++], "Forwards Loop End");

            // test reverse direction & exact boundary
            sequence.Clear();
            idx = 0;

            start.Value = 17;
            endval.Value = 5;
            step.Value = 2;
            runtime.ExecuteImpulseImport(0, context);

            Assert.AreEqual(2 + 7, sequence.Count);

            idx = 0;
            Assert.AreEqual(-1, sequence[idx++], "Reverse Loop Start");

            for (int i = 17; i >= 5; i -= 2)
                Assert.AreEqual(i, sequence[idx++], "Reverse Loop Iteration");

            Assert.AreEqual(-2, sequence[idx++], "Reverse Loop End");

            // test overflow
            sequence.Clear();
            idx = 0;

            start.Value = int.MaxValue - 2;
            endval.Value = int.MaxValue;
            step.Value = 1;
            runtime.ExecuteImpulseImport(0, context);

            runtime.EndStackFrame(context);

            Assert.AreEqual(2 + 3, sequence.Count);

            Assert.AreEqual(-1, sequence[idx++], "Overflow Loop Start");

            for (int i = 2; i >= 0; i--)
                Assert.AreEqual(int.MaxValue - i, sequence[idx++], "Overflow Loop Iteration");

            Assert.AreEqual(-2, sequence[idx++], "Overflow Loop End");
        }
    }
}
