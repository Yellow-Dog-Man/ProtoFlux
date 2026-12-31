using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ProtoFlux.Runtimes.Execution;
using ExecutionContext = ProtoFlux.Runtimes.Execution.ExecutionContext;

namespace ProtoFlux.Core.TestNodes
{
    public class TestComparisonNode : ValueFunctionNode<ExecutionContext, bool>
    {
        public ValueArgument<float> A;
        public ValueArgument<float> B;

        protected override bool Compute(ExecutionContext context)
        {
            var _a = A.ReadValue(context);
            var _b = B.ReadValue(context);

            return _a > _b;
        }
    }

    public class TestComparisonNodeInt : ValueFunctionNode<ExecutionContext, bool>
    {
        public ValueArgument<int> A;
        public ValueArgument<int> B;

        protected override bool Compute(ExecutionContext context)
        {
            var _a = A.ReadValue(context);
            var _b = B.ReadValue(context);

            return _a > _b;
        }
    }
}
