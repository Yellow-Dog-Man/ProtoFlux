using ProtoFlux.Runtimes.Execution;
using ProtoFlux.Runtimes.Execution.Nodes;
using ExecutionContext = ProtoFlux.Runtimes.Execution.ExecutionContext;
using ProtoFlux.Core.TestNodes;

namespace ProtoFlux.Core.Tests
{
    [TestClass]
    public class EvaluationSequenceTests
    {

        ExecutionRuntime<ExecutionContext> runtime;
        LocalObject<string> variableReused;
        LocalObject<string> variableUsing;
        TestStringConcatNode concatReused;
        TestStringConcatNode concatUsing;

        [TestInitialize]
        public void BuildConcatRuntime()
        {
            var group = new NodeGroup("Group");
            runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var const0 = runtime.AddNode<ObjectConstant<string>>();
            var const1 = runtime.AddNode<ObjectConstant<string>>();
            concatReused = runtime.AddNode<TestStringConcatNode>();
            var writeReused = runtime.AddNode<ObjectWrite<string>>();
            variableReused = runtime.AddNode<LocalObject<string>>();
            concatUsing = runtime.AddNode<TestStringConcatNode>();
            var writeUsing = runtime.AddNode<ObjectWrite<string>>();
            variableUsing = runtime.AddNode<LocalObject<string>>();

            const0.Value = "Test";
            const1.Value = "Blap";

            concatReused.A.Source = const0;
            concatReused.B.Source = const1;

            concatUsing.A.Source = concatReused;
            concatUsing.B.Source = concatReused;

            writeReused.Value.Source = concatReused;
            writeReused.Variable.Target = variableReused;
            writeUsing.Value.Source = concatUsing;
            writeUsing.Variable.Target = variableUsing;

            runtime.AddImpulseImport(writeReused);
            runtime.AddImpulseImport(writeUsing);

            runtime.Rebuild();
        }

        /// <summary>
        /// This test expects that the given group is split in two evaluation sequences where one is computing the shared value and the other uses the shared value.
        /// </summary>
        [TestMethod]
        public void EvaluationSequences_AreSplitWithReuse()
        {
            Assert.MatchesRegex("^.*ObjectConstant.*\n.*ObjectConstant.*\n.*TestStringConcatNode.*\n.*PopToLocal.*\n$", runtime.GetEvaluationSequenceDebug(concatReused), "Expected both operands, the operation and PopToLocal!");
            //Only a single EvaluationSequence is expected. Evaluating it a second time would only check the cache and skip processing
            Assert.MatchesRegex("^.*EvaluationSequence.*\n(---.*\n)*.*TestStringConcatNode.*\n$", runtime.GetEvaluationSequenceDebug(concatUsing), "Expected evaluation of the shared value and the operator!");
        }
        /// <summary>
        /// This test evaluates both parts in different combinations.
        /// </summary>
        [TestMethod]
        public void EvaluationSequences_WithReuseComputeProperly()
        {
            {
                var context = new ExecutionContext();

                runtime.BeginStackFrame(context);

                runtime.ExecuteImpulseImport(0, context);

                Assert.AreEqual("TestBlap", variableReused.Read(context), "Expected shared value to compute!");

                runtime.EndStackFrame(context);
            }

            {
                var context = new ExecutionContext();

                runtime.BeginStackFrame(context);

                runtime.ExecuteImpulseImport(1, context);

                Assert.AreEqual("TestBlapTestBlap", variableUsing.Read(context), "Expected consumer of shared value to compute!");

                runtime.EndStackFrame(context);
            }

            {
                var context = new ExecutionContext();

                runtime.BeginStackFrame(context);

                runtime.ExecuteImpulseImport(0, context);
                runtime.ExecuteImpulseImport(1, context);

                Assert.AreEqual("TestBlap", variableReused.Read(context), "Expected shared value to compute!");
                Assert.AreEqual("TestBlapTestBlap", variableUsing.Read(context), "Expected consumer of shared value to compute!");

                runtime.EndStackFrame(context);
            }

            {
                var context = new ExecutionContext();

                runtime.BeginStackFrame(context);

                runtime.ExecuteImpulseImport(1, context);
                runtime.ExecuteImpulseImport(0, context);

                Assert.AreEqual("TestBlap", variableReused.Read(context), "Expected shared value to compute!");
                Assert.AreEqual("TestBlapTestBlap", variableUsing.Read(context), "Expected consumer of shared value to compute!");

                runtime.EndStackFrame(context);
            }
        }
    }
}