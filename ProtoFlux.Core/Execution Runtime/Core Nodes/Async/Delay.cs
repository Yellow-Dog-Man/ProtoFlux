using System;
using System.Threading.Tasks;
using ProtoFlux.Core;

namespace ProtoFlux.Runtimes.Execution.Nodes
{
    [NodeCategory("Flow")]
    [NodeName("Time Delay")]
    [NodeOverload("Core.Delay")]
    public abstract class DelayTime : AsyncActionFlowNode<ExecutionContext>
    {
        public AsyncCall OnTriggered;

        protected virtual void BeforeDelay(ExecutionContext context) {  }
        protected abstract TimeSpan GetDuration(ExecutionContext context);

        protected override async Task Do(ExecutionContext context)
        {
            var duration = GetDuration(context);

            var delayTask = Task.Delay(duration.CompareTo(TimeSpan.Zero) > 0? duration : TimeSpan.Zero);

            BeforeDelay(context);

            await OnTriggered.ExecuteAsync(context);

            await delayTask;
        }
    }

    [NodeName("Delay")]
    public class DelayTimeSpan : DelayTime
    {
        public ValueInput<TimeSpan> Duration;

        protected override TimeSpan GetDuration(ExecutionContext context) => Duration.Evaluate(context);
    }

    [NodeName("Delay")]
    public class DelaySecondsInt : DelayTime
    {
        public ValueInput<int> Duration;

        protected override TimeSpan GetDuration(ExecutionContext context) => TimeSpan.FromSeconds(Duration.Evaluate(context));
    }

    [NodeName("Delay")]
    public class DelaySecondsFloat : DelayTime
    {
        public ValueInput<float> Duration;

        protected override TimeSpan GetDuration(ExecutionContext context) => TimeSpan.FromSeconds(Duration.Evaluate(context));
    }

    [NodeName("Delay")]
    public class DelaySecondsDouble : DelayTime
    {
        public ValueInput<double> Duration;

        protected override TimeSpan GetDuration(ExecutionContext context) => TimeSpan.FromSeconds(Duration.Evaluate(context));
    }

    [NodeName("Time Delay with Data")]
    [NodeOverload("Core.DelayWithData")]
    public abstract class DelayTimeWithValue<T> : DelayTime
        where T : unmanaged
    {
        public ValueInput<T> Value;
        public readonly ValueOutput<T> DelayedValue;

        protected override void BeforeDelay(ExecutionContext context)
        {
            DelayedValue.Write(Value.Evaluate(context), context);
        }
    }

    public class DelayWithValueTimeSpan<T> : DelayTimeWithValue<T>
        where T : unmanaged
    {
        public ValueInput<TimeSpan> Duration;

        protected override TimeSpan GetDuration(ExecutionContext context) => Duration.Evaluate(context);
    }

    public class DelayWithValueSecondsInt<T> : DelayTimeWithValue<T>
        where T : unmanaged
    {
        public ValueInput<int> Duration;

        protected override TimeSpan GetDuration(ExecutionContext context) => TimeSpan.FromSeconds(Duration.Evaluate(context));
    }

    public class DelayWithValueSecondsFloat<T> : DelayTimeWithValue<T>
        where T : unmanaged
    {
        public ValueInput<float> Duration;

        protected override TimeSpan GetDuration(ExecutionContext context) => TimeSpan.FromSeconds(Duration.Evaluate(context));
    }

    public class DelayWithValueSecondsDouble<T> : DelayTimeWithValue<T>
        where T : unmanaged
    {
        public ValueInput<double> Duration;

        protected override TimeSpan GetDuration(ExecutionContext context) => TimeSpan.FromSeconds(Duration.Evaluate(context));
    }

    [NodeName("Time Delay with Data")]
    [NodeOverload("Core.DelayWithData")]
    public abstract class DelayTimeWithObject<T> : DelayTime
    {
        public ObjectInput<T> Value;
        public readonly ObjectOutput<T> DelayedValue;

        protected override void BeforeDelay(ExecutionContext context)
        {
            DelayedValue.Write(Value.Evaluate(context), context);
        }
    }

    public class DelayWithObjectTimeSpan<T> : DelayTimeWithObject<T>
    {
        public ValueInput<TimeSpan> Duration;

        protected override TimeSpan GetDuration(ExecutionContext context) => Duration.Evaluate(context);
    }

    public class DelayWithObjectSecondsInt<T> : DelayTimeWithObject<T>
    {
        public ValueInput<int> Duration;

        protected override TimeSpan GetDuration(ExecutionContext context) => TimeSpan.FromSeconds(Duration.Evaluate(context));
    }

    public class DelayWithObjectSecondsFloat<T> : DelayTimeWithObject<T>
    {
        public ValueInput<float> Duration;

        protected override TimeSpan GetDuration(ExecutionContext context) => TimeSpan.FromSeconds(Duration.Evaluate(context));
    }

    public class DelayWithObjectSecondsDouble<T> : DelayTimeWithObject<T>
    {
        public ValueInput<double> Duration;

        protected override TimeSpan GetDuration(ExecutionContext context) => TimeSpan.FromSeconds(Duration.Evaluate(context));
    }
}
