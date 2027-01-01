using ProtoFlux.Runtimes.Execution;
using ProtoFlux.Runtimes.Execution.Nodes;
using ExecutionContext = ProtoFlux.Runtimes.Execution.ExecutionContext;

namespace ProtoFlux.Core.Tests
{
    [TestClass]
    public class IsNullTests
    {
        [TestMethod]
        public void IsNull()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var objectImport = runtime.AddObjectImport<object?>();

			var isNull = runtime.AddNode<IsNull<object?>>();

            isNull.Instance.Source = objectImport;

            runtime.AddExport(isNull);

            runtime.Rebuild();

            var context = new ExecutionContext();

            runtime.BeginStackFrame(context);
            runtime.SetObjectImport<object?>(objectImport, null, context);
            runtime.RunEvaluation(context);
            runtime.EndStackFrame(context);

            var result = context.Values.Pop<bool>();

            Assert.IsTrue(result, "null should be null.");

            runtime.BeginStackFrame(context);
            runtime.SetObjectImport<object?>(objectImport, new(), context);
            runtime.RunEvaluation(context);
            runtime.EndStackFrame(context);

            result = context.Values.Pop<bool>();

            Assert.IsFalse(result, "An object should not be null.");
        }

        [TestMethod]
        public void NotNull()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var objectImport = runtime.AddObjectImport<object?>();

			var isNull = runtime.AddNode<NotNull<object?>>();

            isNull.Instance.Source = objectImport;

            runtime.AddExport(isNull);

            runtime.Rebuild();

            var context = new ExecutionContext();

            runtime.BeginStackFrame(context);
            runtime.SetObjectImport<object?>(objectImport, null, context);
            runtime.RunEvaluation(context);
            runtime.EndStackFrame(context);

            var result = context.Values.Pop<bool>();

            Assert.IsFalse(result, "null should't be not null.");

            runtime.BeginStackFrame(context);
            runtime.SetObjectImport<object?>(objectImport, new(), context);
            runtime.RunEvaluation(context);
            runtime.EndStackFrame(context);

            result = context.Values.Pop<bool>();

            Assert.IsTrue(result, "An object should be not null.");
        }
    }
}