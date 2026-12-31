using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ProtoFlux.Core;

namespace ProtoFlux.Runtimes.Execution.Nodes
{
    [NodeCategory("Flow")]
    [NodeName("Range Loop")]
    [NodeOverload("Core.RangeLoop")]
    public class RangeLoopInt : ActionNode<ExecutionContext>
    {
        public override bool CanBeEvaluated => false;

        public ValueInput<int> Start;
        public ValueInput<int> End;
        [DefaultValue(1)]
        public ValueInput<int> StepSize;

        public Call LoopStart;
        public Call LoopIteration;
        public Continuation LoopEnd;

        public readonly ValueOutput<int> Current;

        protected override IOperation Run(ExecutionContext context)
        {
            var _start = Start.Evaluate(context);
            var _end = End.Evaluate(context);
            var _stepSize = StepSize.Evaluate(context);

            LoopStart.Execute(context);

            if(_stepSize > 0)
            {
                var current = (long)_start;

                if (_start > _end)
                {
                    // reverse direction
                    while(current >= _end)
                    {
                        if (context.AbortExecution)
                            throw new ExecutionAbortedException(Runtime as IExecutionRuntime, this, LoopIteration.Target, false);

                        Current.Write((int)current, context);
                        LoopIteration.Execute(context);

                        current -= _stepSize;
                    }
                }
                else
                {
                    while(current <= _end)
                    {
                        if (context.AbortExecution)
                            throw new ExecutionAbortedException(Runtime as IExecutionRuntime, this, LoopIteration.Target, false);

                        Current.Write((int)current, context);
                        LoopIteration.Execute(context);

                        current += _stepSize;
                    }
                }
            }

            return LoopEnd.Target;
        }
    }
}
