using ProtoFlux.Runtimes.Execution;
using ExecutionContext = ProtoFlux.Runtimes.Execution.ExecutionContext;

namespace ProtoFlux.Core.TestNodes
{
    public class TestLessThanOrEqualNodeFloat : ValueFunctionNode<ExecutionContext, bool>
    {
        public ValueArgument<float> A;
        public ValueArgument<float> B;

        protected override bool Compute(ExecutionContext context)
        {
            var _a = A.ReadValue(context);
            var _b = B.ReadValue(context);

            return _a <= _b;
        }
    }
}
