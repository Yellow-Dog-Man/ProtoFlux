using ProtoFlux.Core.TestNodes;
using ProtoFlux.Runtimes.Execution;
using ProtoFlux.Runtimes.Execution.Nodes;

using ExecutionContext = ProtoFlux.Runtimes.Execution.ExecutionContext;

namespace ProtoFlux.Core.Tests
{
    [TestClass]
    public class DelayTests
    {
        [TestMethod]
        public async Task BasicOperation()
        {
            var group = new NodeGroup("Test");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var timeSpan = runtime.AddValueConstant(TimeSpan.FromMilliseconds(100));
            var delay = runtime.AddNode<DelayTimeSpan>();
            var asyncNode = runtime.AddNode<TestAsyncImpulseNode>();
            var triggerAsyncNode = runtime.AddNode<TestAsyncImpulseNode>();

            runtime.AddAsyncImpulseImport(delay);

            bool delayImpulseTriggered = false;
            bool triggerImpulseTriggered = false;

            asyncNode.OnTriggered = async () => delayImpulseTriggered = true;
            triggerAsyncNode.OnTriggered += async () => triggerImpulseTriggered = true;

            delay.Next.Target = asyncNode;
            delay.OnTriggered.Target = triggerAsyncNode;
            delay.Duration.Source = timeSpan;

            Assert.IsNull(runtime.ValidateImpulseConnections());

            runtime.Rebuild();

            var context = new ExecutionContext();

            runtime.BeginStackFrame(context);
            var task = runtime.ExecuteAsyncImpulseImport(0, context);
            Assert.IsTrue(triggerImpulseTriggered, "OnTriggered should run right away.");
            Assert.IsFalse(delayImpulseTriggered, "Continuation should not run right away.");
            await Task.Delay(200);
            Assert.IsTrue(delayImpulseTriggered, "Continuation should have run after the duration has passed.");
            await task;
            runtime.EndStackFrame(context);
        }

        [TestMethod]
        public async Task NegativeDelay()
        {

            foreach (int negativeDelay in new List<int>([-100, -1]))
            {
                var group = new NodeGroup("Test");
                var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

                var timeSpan = runtime.AddValueConstant(TimeSpan.FromMilliseconds(negativeDelay));
                var delay = runtime.AddNode<DelayTimeSpan>();
                var asyncNode = runtime.AddNode<TestAsyncImpulseNode>();
                var triggerAsyncNode = runtime.AddNode<TestAsyncImpulseNode>();

                runtime.AddAsyncImpulseImport(delay);

                bool delayImpulseTriggered = false;
                bool triggerImpulseTriggered = false;

                asyncNode.OnTriggered = async () => delayImpulseTriggered = true;
                triggerAsyncNode.OnTriggered += async () => triggerImpulseTriggered = true;

                delay.Next.Target = asyncNode;
                delay.OnTriggered.Target = triggerAsyncNode;
                delay.Duration.Source = timeSpan;

                Assert.IsNull(runtime.ValidateImpulseConnections());

                runtime.Rebuild();

                var context = new ExecutionContext();

                runtime.BeginStackFrame(context);
                var task = runtime.ExecuteAsyncImpulseImport(0, context);
                Assert.IsTrue(delayImpulseTriggered, "Negative delays should behave as 0.");
                Assert.IsTrue(triggerImpulseTriggered, "OnTriggered should always run.");
                runtime.EndStackFrame(context);
            }
        }

        [TestMethod]
        public async Task NanDelay()
        {
            var group = new NodeGroup("Test");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var nanInputFloat = runtime.AddValueConstant(float.NaN);
            var nanInputDouble = runtime.AddValueConstant(double.NaN);
            var asyncNode = runtime.AddNode<TestAsyncImpulseNode>();
            var triggerAsyncNode = runtime.AddNode<TestAsyncImpulseNode>();

            var delaySecondsFloat = runtime.AddNode<DelaySecondsFloat>();
            delaySecondsFloat.Next.Target = asyncNode;
            delaySecondsFloat.OnTriggered.Target = triggerAsyncNode;
            delaySecondsFloat.Duration.Source = nanInputFloat;
            runtime.AddAsyncImpulseImport(delaySecondsFloat);

            var delaySecondsDouble = runtime.AddNode<DelaySecondsDouble>();
            delaySecondsDouble.Next.Target = asyncNode;
            delaySecondsDouble.OnTriggered.Target = triggerAsyncNode;
            delaySecondsDouble.Duration.Source = nanInputDouble;
            runtime.AddAsyncImpulseImport(delaySecondsDouble);

            var delayWithValueSecondsFloat = runtime.AddNode<DelayWithValueSecondsFloat<bool>>();
            delayWithValueSecondsFloat.Next.Target = asyncNode;
            delayWithValueSecondsFloat.OnTriggered.Target = triggerAsyncNode;
            delayWithValueSecondsFloat.Duration.Source = nanInputFloat;
            runtime.AddAsyncImpulseImport(delayWithValueSecondsFloat);

            var delayWithValueSecondsDouble = runtime.AddNode<DelayWithValueSecondsDouble<bool>>();
            delayWithValueSecondsDouble.Next.Target = asyncNode;
            delayWithValueSecondsDouble.OnTriggered.Target = triggerAsyncNode;
            delayWithValueSecondsDouble.Duration.Source = nanInputDouble;
            runtime.AddAsyncImpulseImport(delayWithValueSecondsDouble);

            var delayWithObjectSecondsFloat = runtime.AddNode<DelayWithObjectSecondsFloat<object>>();
            delayWithObjectSecondsFloat.Next.Target = asyncNode;
            delayWithObjectSecondsFloat.OnTriggered.Target = triggerAsyncNode;
            delayWithObjectSecondsFloat.Duration.Source = nanInputFloat;
            runtime.AddAsyncImpulseImport(delayWithObjectSecondsFloat);

            var delayWithObjectSecondsDouble = runtime.AddNode<DelayWithObjectSecondsDouble<object>>();
            delayWithObjectSecondsDouble.Next.Target = asyncNode;
            delayWithObjectSecondsDouble.OnTriggered.Target = triggerAsyncNode;
            delayWithObjectSecondsDouble.Duration.Source = nanInputDouble;
            runtime.AddAsyncImpulseImport(delayWithObjectSecondsDouble);

            for (var impulseImportIndex = 0; impulseImportIndex < runtime.ImpulseImportsCount; impulseImportIndex++)
            {
                bool delayImpulseTriggered = false;
                bool triggerImpulseTriggered = false;

                asyncNode.OnTriggered = async () => delayImpulseTriggered = true;
                triggerAsyncNode.OnTriggered += async () => triggerImpulseTriggered = true;

                Assert.IsNull(runtime.ValidateImpulseConnections());

                runtime.Rebuild();

                var context = new ExecutionContext();

                runtime.BeginStackFrame(context);
                var task = runtime.ExecuteAsyncImpulseImport(impulseImportIndex, context);
                Assert.IsTrue(delayImpulseTriggered, "Delays for NaN seconds should behave as 0.");
                Assert.IsTrue(triggerImpulseTriggered, "OnTriggered should always run.");
                runtime.EndStackFrame(context);
            }
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(10)]
        [DataRow(100)]
        [DataRow(1000)]
        [DataRow(10000)]
        [DataRow(100000)]
        [DataRow(1000000)]
        [DataRow(10000000)]
        public async Task ExcessiveDelayCallsOnTriggered(int totalDays)
        {
            TimeSpan delayTimeSpan = TimeSpan.FromDays(totalDays);

            var group = new NodeGroup("Test");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var timeSpan = runtime.AddValueConstant(delayTimeSpan);
            var delay = runtime.AddNode<DelayTimeSpan>();
            var asyncNode = runtime.AddNode<TestAsyncImpulseNode>();
            var triggerAsyncNode = runtime.AddNode<TestAsyncImpulseNode>();

            runtime.AddAsyncImpulseImport(delay);

            bool delayImpulseTriggered = false;
            bool triggerImpulseTriggered = false;

            asyncNode.OnTriggered = async () => delayImpulseTriggered = true;
            triggerAsyncNode.OnTriggered += async () => triggerImpulseTriggered = true;

            delay.Next.Target = asyncNode;
            delay.OnTriggered.Target = triggerAsyncNode;
            delay.Duration.Source = timeSpan;

            Assert.IsNull(runtime.ValidateImpulseConnections());

            runtime.Rebuild();

            var context = new ExecutionContext();

            runtime.BeginStackFrame(context);
            var task = runtime.ExecuteAsyncImpulseImport(0, context);
            await Task.WhenAny(
                Task.Delay(TimeSpan.FromMilliseconds(50)),
                task);
            Assert.IsTrue(triggerImpulseTriggered, "OnTriggered should always run.");
            Assert.IsFalse(delayImpulseTriggered, "Excessive delay should not have triggered the next node.");
            Assert.IsFalse(task.IsCompleted, "Excessive delay Task should not have completed.");
        }

        [TestMethod]
        public async Task DelayedValues()
        {
            var group = new NodeGroup("Test");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var valueInput = runtime.AddNode<ValueConstant<int>>();
            var timeSpan = runtime.AddValueConstant(TimeSpan.FromMilliseconds(100));
            var delayWithValue = runtime.AddNode<DelayWithValueTimeSpan<int>>();
            var eval = runtime.AddNode<TestEvaluateValueOnImpulseNode<int>>();

            runtime.AddAsyncImpulseImport(delayWithValue);

            delayWithValue.Next.Target = eval;
            delayWithValue.Duration.Source = timeSpan;
            delayWithValue.Value.Source = valueInput;

            List<int> outValues = [];

            eval.OnTriggered += async (value) => outValues.Add(value);
            eval.Value.Source = delayWithValue.DelayedValue;

            Assert.IsNull(runtime.ValidateImpulseConnections());

            runtime.Rebuild();

            var impulses = new List<Task>();
            var contexts = new List<ExecutionContext>();
            const int numberOfImpulses = 10;
            for (var i = 0; i < numberOfImpulses; i++)
            {
                var context = new ExecutionContext();
                runtime.BeginStackFrame(context);
                valueInput.Value = i;
                impulses.Add(runtime.ExecuteAsyncImpulseImport(0, context));
            }
            foreach (Task task in impulses)
            {
                await task;
            }
            bool allThere = outValues.Count == numberOfImpulses;
            for (var i = 0; i < numberOfImpulses; i++)
            {
                if (!outValues.Contains(i))
                {
                    allThere = false;
                    break;
                }
            }
            foreach (var context in contexts)
            {
                runtime.EndStackFrame(context);
            }

            Assert.IsTrue(allThere, "The values of multiple simultaneous impulses to a Delay with Value do not interfere with each other and all come out the other side.");
        }
    }
}
