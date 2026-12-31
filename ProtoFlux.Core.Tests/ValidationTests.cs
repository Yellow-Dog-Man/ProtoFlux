using ProtoFlux.Core;
using ProtoFlux.Runtimes.Execution;
using ProtoFlux.Runtimes.Execution.Nodes;
using ExecutionContext = ProtoFlux.Runtimes.Execution.ExecutionContext;
using ProtoFlux.Core.TestNodes;
using System.Text;

namespace ProtoFlux.Core.Tests
{
    [TestClass]
    public class ValidationTests
    {
        [TestMethod]
        public void EvaluationLoop()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var relay0 = runtime.AddNode<ValueRelay<double>>();
            var relay1 = runtime.AddNode<ValueRelay<double>>();
            var import = runtime.AddValueImport<double>();
            runtime.AddExport(relay1);

            relay0.Input.Source = import;
            relay1.Input.Source = relay0;

            Assert.IsTrue(group.AreEvaluationConnectionsValid());

            relay0.Input.Source = relay1;

            Assert.IsFalse(group.AreEvaluationConnectionsValid());
        }

        [TestMethod]
        public void ImpulseLoop()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var relay0 = runtime.AddNode<ContinuationRelay>();
            var relay1 = runtime.AddNode<ContinuationRelay>();
            var export = runtime.AddCallExport();
            runtime.AddImpulseImport(relay0);

            relay0.Next.Target = relay1;
            relay1.Next.Target = export;

            Assert.AreEqual(null, group.ValidateImpulseConnections());

            runtime.Rebuild();

            relay1.Next.Target = relay0;

            Assert.IsNotNull(group.ValidateImpulseConnections());
        }

        [TestMethod]
        public void ImpulseLoopWithCall()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var relay0 = runtime.AddNode<ContinuationRelay>();
            var relay1 = runtime.AddNode<ContinuationRelay>();
            var relay2 = runtime.AddNode<ContinuationRelay>();
            var sequence = runtime.AddNode<Sequence>();
            var export = runtime.AddCallExport();
            runtime.AddImpulseImport(relay0);

            relay0.Next.Target = sequence;

            sequence.Calls.AddImpulse(relay1);
            sequence.Calls.AddImpulse(relay2);

            // This will make it loop back onto itself, but this is fine, because it's a call
            sequence.Calls.AddImpulse(relay0);

            relay1.Next.Target = export;
            relay2.Next.Target = sequence;

            Assert.AreEqual(null, group.ValidateImpulseConnections(), "This setup is valid, even though there is a loop, because Sequence uses calls");

            runtime.Rebuild();

            relay1.Next.Target = relay0;

            Assert.AreEqual(null, group.ValidateImpulseConnections(), "This setup is valid, even though there is a loop, because Sequence uses calls");

            runtime.Rebuild();
        }

        [TestMethod]
        public void ImpulseLoopWithIf()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var externalCall = runtime.AddNode<ExternalCall<ExecutionContext>>();
            var @if = runtime.AddNode<If>();
            var relay = runtime.AddNode<ContinuationRelay>();

            externalCall.Target.Target = @if;
            @if.OnTrue.Target = relay;
            relay.Next.Target = @if;

            Assert.IsNotNull(group.ValidateImpulseConnections());
        }

        [TestMethod]
        public void PossibleContinuationsLoop()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var startRelay = runtime.AddNode<ContinuationRelay>();
            var testNode = runtime.AddNode<TestPossibleContiuationsFlow>();
            var endRelay = runtime.AddNode<ContinuationRelay>();

            runtime.AddImpulseImport(startRelay);

            startRelay.Next.Target = testNode.First;
            testNode.OnFirst.Target = testNode.Second;
            testNode.OnSecond.Target = endRelay;

            Assert.AreEqual(null, group.ValidateImpulseConnections(), "The flow goes from first to second and then ends. This is ok.");

            runtime.Rebuild();

            endRelay.Next.Target = testNode.First;

            Assert.IsNotNull(group.ValidateImpulseConnections(), "The second flow goes back into the first, which is infinite loop. Not ok.");

            endRelay.Next.Target = null;

            Assert.AreEqual(null, group.ValidateImpulseConnections(), "We rest it back to previous state, this is ok again.");

            runtime.Rebuild();

            testNode.OnSecond.Target = testNode.Second;

            Assert.IsNotNull(group.ValidateImpulseConnections(), "The second flow back into itself. This is not ok");
        }

        [TestMethod]
        public void ImpulseLoopWithAsyncFor()
        {
            // This is Earthmark's fault
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var asyncFor = runtime.AddNode<AsyncFor>();
            var relay = runtime.AddNode<ContinuationRelay>();
            runtime.AddAsyncImpulseImport(relay);

            relay.Next.Target = asyncFor;

            Assert.IsNull(group.ValidateImpulseConnections());

            asyncFor.LoopEnd.Target = asyncFor;

            Assert.IsNotNull(group.ValidateImpulseConnections());
        }

        // Connecting nodes with multiple cyclic paths can cause an infinite loop/recursion that causes a freeze.
        // See https://github.com/Yellow-Dog-Man/Resonite-Issues/issues/2750
        [TestMethod]
        public void ImpulseLoopWithForAndTwoConnections()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var forNode = runtime.AddNode<For>();

            Assert.IsNull(group.ValidateImpulseConnections());

            forNode.LoopEnd.Target = forNode;
            forNode.LoopIteration.Target = forNode;

            //runtime.Rebuild(); //would freeze
            Assert.IsNotNull(group.ValidateImpulseConnections());
        }

        // For some node groups, the impulse validation could take a *very* long time.
        // This test is a bit of a stress test to see if the performance can be improved.
        // See https://github.com/Yellow-Dog-Man/Resonite-Issues/issues/1467
        [TestMethod]
        [Timeout(5000)]
        public void ImpulseValidationPerformance()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var multiplexers = new[] {
                runtime.AddNode<ImpulseMultiplexer>(),
                runtime.AddNode<ImpulseMultiplexer>(),
                runtime.AddNode<ImpulseMultiplexer>(),
                runtime.AddNode<ImpulseMultiplexer>(),
                runtime.AddNode<ImpulseMultiplexer>(),
                runtime.AddNode<ImpulseMultiplexer>(),
                runtime.AddNode<ImpulseMultiplexer>(),
                runtime.AddNode<ImpulseMultiplexer>(),
                runtime.AddNode<ImpulseMultiplexer>(),
                runtime.AddNode<ImpulseMultiplexer>(),
            };

            for (int i = 1; i < multiplexers.Length; i++)
            {
                var previous = multiplexers[i - 1];
                var current = multiplexers[i];

                for (int j = 0; j < 8; j++)
                {
                    previous.Impulses.AddImpulse(current);
                }
            }

            Assert.IsNull(runtime.ValidateImpulseConnections(), "This setup should be valid");
        }

        [TestMethod]
        public void SyncToAsyncContinuation()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var sync0 = runtime.AddNode<ContinuationRelay>();
            var sync1 = runtime.AddNode<ContinuationRelay>();
            var async2 = runtime.AddNode<TestAsyncImpulseNode>();
            var async3 = runtime.AddNode<TestAsyncImpulseNode>();
            var sync4 = runtime.AddNode<ContinuationRelay>();

            runtime.AddSyncImpulseImport(sync0);
            runtime.AddAsyncImpulseImport(sync1);

            sync1.Next.Target = async2;
            async2.Next.Target = async3;
            async3.Next.Target = sync4;

            sync0.Next.Target = sync4;

            Assert.IsTrue(sync1.ReachesAsyncOperation(), "Sync1 reaches async operation");
            Assert.IsFalse(sync0.ReachesAsyncOperation(), "Sync0 doesn't reach async operation");

            Assert.AreEqual(null, runtime.ValidateImpulseConnections(), "All flows are currently valid, sync doesn't flow into async");

            Assert.IsFalse(sync0.CanImpulse(0, sync1), "Sync0 cannot impulse sync1, because it sync1 reaches async operation");

            sync0.Next.Target = sync1;

            Assert.IsNotNull(runtime.ValidateImpulseConnections(), "Flows are now invalid, sync0 reaches into async operation, but it's triggered from sync import");
        }

        [TestMethod]
        public void AsyncFromSyncCall()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var @for = runtime.AddNode<For>();
            var syncNode = runtime.AddNode<ContinuationRelay>();
            var asyncNode = runtime.AddNode<TestAsyncImpulseNode>();
            
            runtime.AddAsyncImpulseImport(@for);

            syncNode.Next.Target = asyncNode;

            Assert.IsFalse(@for.CanImpulse(nameof(@for.LoopStart), syncNode), "LoopStart can't impulse - it's a sync call that will reach async");
            Assert.IsFalse(@for.CanImpulse(nameof(@for.LoopIteration), syncNode), "LoopIteration can't impulse - it's a sync call that will reach async");
            Assert.IsTrue(@for.CanImpulse(nameof(@for.LoopEnd), syncNode), "LoopEnd can impulse - it's a continuation");

            Assert.AreEqual(null, runtime.ValidateImpulseConnections(), "Nodes aren't plugged yet, connections should be valid");

            @for.LoopIteration.Target = syncNode;

            Assert.IsNotNull(runtime.ValidateImpulseConnections(), "Iteration reaches async, should not be valid");

            @for.LoopIteration.Target = null;
            @for.LoopEnd.Target = syncNode;

            Assert.AreEqual(null, runtime.ValidateImpulseConnections(), "LoopEnd is continuation, can reach async");

            @for.LoopIteration.Target = syncNode;
            syncNode.Next.Target = null;

            Assert.AreEqual(null, runtime.ValidateImpulseConnections(), "Sync node no longer reaches async, iteration can target it now");
        }

        [TestMethod]
        public void UnreachableContinuationLoop()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var delay = runtime.AddNode<DelaySecondsFloat>();
            var @if = runtime.AddNode<If>();

            delay.Next.Target = @if;
            @if.OnTrue.Target = @if;

            Assert.IsNotNull(runtime.ValidateImpulseConnections(), "Must not be null. This is a loose continuation loop, which should still end up invalidating.");
        }

        [TestMethod]
        public void AsyncResumption()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var call = runtime.AddNode<ExternalAsyncCall<ExecutionContext>>();
            var delay = runtime.AddNode<DelaySecondsFloat>();
            var @if = runtime.AddNode<If>();
            var write = runtime.AddNode<ValueWrite<int>>();
            var asyncFor = runtime.AddNode<AsyncFor>();
            var startAsync = runtime.AddNode<TestAsyncResumptionNode>();
            var relay = runtime.AddNode<ContinuationRelay>();

            call.Target.Target = delay;
            delay.Next.Target = @if;
            @if.OnTrue.Target = write;
            write.OnWritten.Target = asyncFor;
            asyncFor.LoopStart.Target = startAsync;
            startAsync.Next.Target = relay;
            relay.Next.Target = delay;

            Assert.IsNull(runtime.ValidateImpulseConnections(), "Must be null, this is a valid flow - the async resumption breaks the loop");
        }

        [TestMethod]
        public void SyncToAsync()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var startAsync = runtime.AddNode<TestAsyncResumptionNode>();
            var delay = runtime.AddNode<DelaySecondsFloat>();
            var callNode = runtime.AddNode<ExternalCall<ExecutionContext>>();
            var relay = runtime.AddNode<ContinuationRelay>();
            var delay2 = runtime.AddNode<DelaySecondsFloat>();

            startAsync.Next.Target = delay;
            delay.Next.Target = relay;
            callNode.Target.Target = relay;
            relay.Next.Target = delay2;

            Assert.IsNotNull(runtime.ValidateImpulseConnections(), "This setup is invalid, because the ExternalCall is flowing into async call");
        }

        [TestMethod]
        public void MultiplexFlow()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var asyncCall = runtime.AddNode<ExternalAsyncCall<ExecutionContext>>();
            var multiplex = runtime.AddNode<ImpulseMultiplexer>();
            var relay = runtime.AddNode<ContinuationRelay>();
            var delay = runtime.AddNode<DelaySecondsFloat>();

            asyncCall.Target.Target = multiplex;

            multiplex.Impulses.AddImpulse();
            multiplex.Impulses.AddImpulse(relay);
            multiplex.Impulses.AddImpulse();

            relay.Next.Target = delay;

            Assert.IsNull(runtime.ValidateImpulseConnections(), "This setup should be valid");
        }
    }
}
