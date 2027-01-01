using ProtoFlux.Runtimes.Execution;
using ExecutionContext = ProtoFlux.Runtimes.Execution.ExecutionContext;

namespace ProtoFlux.Core.TestNodes
{
    public class TestModuloNode : ValueFunctionNode<ExecutionContext, int>
    {
        public ValueArgument<int> A;
        public ValueArgument<int> B;

        protected override int Compute(ExecutionContext context)
        {
            var _a = A.ReadValue(context);
            var _b = B.ReadValue(context);

            return _a % _b;
        }
    }
}
