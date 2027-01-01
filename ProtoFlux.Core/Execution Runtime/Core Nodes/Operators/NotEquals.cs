using ProtoFlux.Core;
using System.Collections.Generic;

namespace ProtoFlux.Runtimes.Execution.Nodes
{
    [NodeCategory("Operators")]
    [NodeName("!=", true)]
    [NodeOverload("Core.NotEquals")]
    public class ValueNotEquals<T> : ValueFunctionNode<ExecutionContext, bool>
        where T : unmanaged
    {
        public ValueArgument<T> A;
        public ValueArgument<T> B;

        protected override bool Compute(ExecutionContext context) => !NanComparer<T>.Default.Equals(A.ReadValue(context), B.ReadValue(context));
    }

    [NodeCategory("Operators")]
    [NodeName("!=", true)]
    [NodeOverload("Core.NotEquals")]
    public class ObjectNotEquals<T> : ValueFunctionNode<ExecutionContext, bool>
    {
        public ObjectArgument<T> A;
        public ObjectArgument<T> B;

        protected override bool Compute(ExecutionContext context) => !EqualityComparer<T>.Default.Equals(A.ReadObject(context), B.ReadObject(context));
    }
}
