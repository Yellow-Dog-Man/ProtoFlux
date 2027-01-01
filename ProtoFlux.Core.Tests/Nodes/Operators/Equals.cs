using ProtoFlux.Runtimes.Execution;
using ProtoFlux.Runtimes.Execution.Nodes;
using ExecutionContext = ProtoFlux.Runtimes.Execution.ExecutionContext;

namespace ProtoFlux.Core.Tests
{
    [TestClass]
    public class EqualsTests
    {
        [TestMethod]
        public void ValueEquals()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var a = runtime.AddValueImport<float>();
            var b = runtime.AddValueImport<float>();

			var equals = runtime.AddNode<ValueEquals<float>>();

            equals.A.Source = a;
            equals.B.Source = b;

            runtime.AddExport(equals);

            runtime.Rebuild();

            var context = new ExecutionContext();

            runtime.BeginStackFrame(context);
            runtime.SetValueImport<float>(a, 1, context);
            runtime.SetValueImport<float>(b, 1, context);
            runtime.RunEvaluation(context);
            runtime.EndStackFrame(context);

            var result = context.Values.Pop<bool>();

            Assert.IsTrue(result, "1 should equal 1");

            runtime.BeginStackFrame(context);
            runtime.SetValueImport<float>(a, 1, context);
            runtime.SetValueImport<float>(b, 2, context);
            runtime.RunEvaluation(context);
            runtime.EndStackFrame(context);

            result = context.Values.Pop<bool>();

            Assert.IsFalse(result, "1 should not equal 2");
        }

        [TestMethod]
        public void ObjectEquals()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var a = runtime.AddObjectImport<object?>();
            var b = runtime.AddObjectImport<object?>();

			var equals = runtime.AddNode<ObjectEquals<object?>>();

            equals.A.Source = a;
            equals.B.Source = b;

            runtime.AddExport(equals);

            runtime.Rebuild();

            var context = new ExecutionContext();

			object objectA = new();
            runtime.BeginStackFrame(context);
            runtime.SetObjectImport<object?>(a, objectA, context);
            runtime.SetObjectImport<object?>(b, objectA, context);
            runtime.RunEvaluation(context);
            runtime.EndStackFrame(context);

            var result = context.Values.Pop<bool>();

            Assert.IsTrue(result, "An object should equal itself.");

            runtime.BeginStackFrame(context);
            runtime.SetObjectImport<object?>(a, objectA, context);
            runtime.SetObjectImport<object?>(b, new(), context);
            runtime.RunEvaluation(context);
            runtime.EndStackFrame(context);

            result = context.Values.Pop<bool>();

            Assert.IsFalse(result, "Two different objects should not equal each other.");

            runtime.BeginStackFrame(context);
            runtime.SetObjectImport<object?>(a, null, context);
            runtime.SetObjectImport<object?>(b, null, context);
            runtime.RunEvaluation(context);
            runtime.EndStackFrame(context);

            result = context.Values.Pop<bool>();

            Assert.IsTrue(result, "null should equal null");

            runtime.BeginStackFrame(context);
            runtime.SetObjectImport<object?>(a, objectA, context);
            runtime.SetObjectImport<object?>(b, null, context);
            runtime.RunEvaluation(context);
            runtime.EndStackFrame(context);

            result = context.Values.Pop<bool>();

            Assert.IsFalse(result, "an object should not equal null");
        }

        [TestMethod]
        public void FloatNanComparison()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var a = runtime.AddValueImport<float>();
            var b = runtime.AddValueImport<float>();

			var equals = runtime.AddNode<ValueEquals<float>>();

            equals.A.Source = a;
            equals.B.Source = b;

            runtime.AddExport(equals);

            runtime.Rebuild();

            var context = new ExecutionContext();

            runtime.BeginStackFrame(context);
            runtime.SetValueImport<float>(a, float.NaN, context);
            runtime.SetValueImport<float>(b, float.NaN, context);
            runtime.RunEvaluation(context);
            runtime.EndStackFrame(context);

            var result = context.Values.Pop<bool>();

            Assert.IsFalse(result, "NaN should not equal NaN");
        }

        [TestMethod]
        public void DoubleNanComparison()
        {
            var group = new NodeGroup("Group");
            var runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

            var a = runtime.AddValueImport<double>();
            var b = runtime.AddValueImport<double>();

			var equals = runtime.AddNode<ValueEquals<double>>();

            equals.A.Source = a;
            equals.B.Source = b;

            runtime.AddExport(equals);

            runtime.Rebuild();

            var context = new ExecutionContext();

            runtime.BeginStackFrame(context);
            runtime.SetValueImport<double>(a, double.NaN, context);
            runtime.SetValueImport<double>(b, double.NaN, context);
            runtime.RunEvaluation(context);
            runtime.EndStackFrame(context);

            var result = context.Values.Pop<bool>();

            Assert.IsFalse(result, "NaN should not equal NaN");
        }
    }
}