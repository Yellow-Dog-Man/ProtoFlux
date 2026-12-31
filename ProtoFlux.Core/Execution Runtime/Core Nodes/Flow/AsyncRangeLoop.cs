using ProtoFlux.Core;
using System.Threading.Tasks;

namespace ProtoFlux.Runtimes.Execution.Nodes
{
    [NodeCategory("Flow/Async")]
    [NodeName("Async Range Loop")]
    [NodeOverload("Core.AsyncRangeLoop")]
    public class AsyncRangeLoopInt : AsyncActionNode<ExecutionContext>
    {
        public override bool CanBeEvaluated => false;

        public ValueInput<int> Start;
        public ValueInput<int> End;
        [DefaultValue(1)]
        public ValueInput<int> StepSize;

        public AsyncCall LoopStart;
        public AsyncCall LoopIteration;
        public Continuation LoopEnd;

        public readonly ValueOutput<int> Current;

        protected override async Task<IOperation> RunAsync(ExecutionContext context)
        {
            var _start = Start.Evaluate(context);
            var _end = End.Evaluate(context);
            var _stepSize = StepSize.Evaluate(context);

            await LoopStart.ExecuteAsync(context);

            if (_stepSize > 0)
            {
                var current = (long)_start;

                if (_start > _end)
                {
                    // reverse direction
                    while (current >= _end)
                    {
                        if (context.AbortExecution)
                            throw new ExecutionAbortedException(Runtime as IExecutionRuntime, this, LoopIteration.Target, true);

                        Current.Write((int)current, context);
                        await LoopIteration.ExecuteAsync(context);

                        current -= _stepSize;
                    }
                }
                else
                {
                    while (current <= _end)
                    {
                        if (context.AbortExecution)
                            throw new ExecutionAbortedException(Runtime as IExecutionRuntime, this, LoopIteration.Target, true);

                        Current.Write((int)current, context);
                        await LoopIteration.ExecuteAsync(context);

                        current += _stepSize;
                    }
                }
            }

            return LoopEnd.Target;
        }
    }
}
