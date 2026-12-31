using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ProtoFlux.Core;
using static System.Net.Mime.MediaTypeNames;

namespace ProtoFlux.Runtimes.Execution.Nodes
{
    [NodeCategory("Flow")]
    [NodeName("While")]
    public class While : ActionNode<ExecutionContext>
    {
        public ValueInput<bool> Condition;

        public Call LoopStart;
        public Call LoopIteration;
        public Continuation LoopEnd;

        protected override IOperation Run(ExecutionContext context)
        {
            LoopStart.Execute(context);

            while (Condition.Evaluate(context))
            {
                if (context.AbortExecution)
                    throw new ExecutionAbortedException(Runtime as IExecutionRuntime, this, LoopIteration.Target, false);

                LoopIteration.Execute(context);

                // The input is being re-evaluated after LoopIteration was executed.
                // The last operation in LoopIteration could have marked the evaluation as dirty, in which case the evaluated flags weren't cleared yet.
                // We have to explicitly clear the evaluated flags before re-evaluating the condition, otherwise we might be evaluating an outdated value!
                ((IExecutionRuntime)Runtime).ClearEvaluationCache(context);
            }

            return LoopEnd.Target;
        }
    }
}
