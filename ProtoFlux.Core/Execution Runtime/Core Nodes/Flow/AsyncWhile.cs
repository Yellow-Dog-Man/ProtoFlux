using ProtoFlux.Core;
using System.Threading.Tasks;

namespace ProtoFlux.Runtimes.Execution.Nodes
{
    [NodeCategory("Flow/Async")]
    [NodeName("Async While")]
    public class AsyncWhile : AsyncActionNode<ExecutionContext>
    {
        public ValueInput<bool> Condition;

        public AsyncCall LoopStart;
        public AsyncCall LoopIteration;
        public Continuation LoopEnd;

        protected override async Task<IOperation> RunAsync(ExecutionContext context)
        {
            await LoopStart.ExecuteAsync(context);

            while (Condition.Evaluate(context))
            {
                if (context.AbortExecution)
                    throw new ExecutionAbortedException(Runtime as IExecutionRuntime, this, LoopIteration.Target, true);

                await LoopIteration.ExecuteAsync(context);

                // The input is being re-evaluated after LoopIteration was executed.
                // The last operation in LoopIteration could have marked the evaluation as dirty, in which case the evaluated flags weren't cleared yet.
                // We have to explicitly clear the evaluated flags before re-evaluating the condition, otherwise we might be evaluating an outdated value!
                ((IExecutionRuntime)Runtime).ClearEvaluationCache(context);
            }

            return LoopEnd.Target;
        }
    }
}
