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

        protected virtual void BeforeDelay(ExecutionContext context) { }
        protected abstract TimeSpan GetDuration(ExecutionContext context);

        protected override async Task Do(ExecutionContext context)
        {
            var duration = GetDuration(context);

            var delayTask = SafeDelay(duration);

            BeforeDelay(context);

            await OnTriggered.ExecuteAsync(context);

            await delayTask;
        }

        /// <summary>
        /// Creates a <see cref="Task"/> that completes after a given <see cref="TimeSpan"/>.
        /// </summary>
        /// <param name="timeSpan">The <see cref="TimeSpan"/> to delay for.</param>
        /// <returns>A <see cref="Task"/> that will complete after the provided <see cref="TimeSpan"/>.</returns>
        /// <remarks>
        /// <see cref="Task.Delay(TimeSpan)"/> can only handle a certain range of milliseconds. See the implementation of System.Threading.Task.ValidateTimeout for details. This acts as a workaround.
        /// Excessive values will be properly chunked. Values below zero will be clamped to zero.
        /// </remarks>
        private static Task SafeDelay(TimeSpan timeSpan)
        {
            if (timeSpan < TimeSpan.Zero)
                timeSpan = TimeSpan.Zero;

#if !NET11_0
#warning Confirm behavior with the current framework implementation
#endif
            const uint TimerMaxSupportedMilliseconds = 0xfffffffe;

            var requestedMilliseconds = (ulong)timeSpan.TotalMilliseconds;
            if (requestedMilliseconds <= TimerMaxSupportedMilliseconds)
                return Task.Delay(timeSpan);

            return ChunkedDelay();

            async Task ChunkedDelay()
            {
                var timerMaxSupportedDelay = TimeSpan.FromMilliseconds(TimerMaxSupportedMilliseconds);

                // we store ticks instead of DateTimeOffsets because stupid large values can't be stored in one
                var nowTicks = DateTimeOffset.UtcNow.Ticks;
                var targetTimeTicks = nowTicks + timeSpan.Ticks;

                var remainingWait = timeSpan;
                do
                {
                    await Task.Delay(timerMaxSupportedDelay);

                    nowTicks = DateTimeOffset.UtcNow.Ticks; // this will crash after december 31st 9999, oh well
                    remainingWait = TimeSpan.FromTicks(targetTimeTicks - nowTicks);
                }
                while (remainingWait >= timerMaxSupportedDelay);

                if (nowTicks < targetTimeTicks)
                    await Task.Delay(TimeSpan.FromTicks(targetTimeTicks - nowTicks));
            }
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

        protected override TimeSpan GetDuration(ExecutionContext context)
        {
            var duration = Duration.Evaluate(context);
            if (float.IsNaN(duration)) return TimeSpan.Zero;
            return TimeSpan.FromSeconds(duration);
        }
    }

    [NodeName("Delay")]
    public class DelaySecondsDouble : DelayTime
    {
        public ValueInput<double> Duration;

        protected override TimeSpan GetDuration(ExecutionContext context)
        {
            var duration = Duration.Evaluate(context);
            if (double.IsNaN(duration)) return TimeSpan.Zero;
            return TimeSpan.FromSeconds(duration);
        }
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

        protected override TimeSpan GetDuration(ExecutionContext context)
        {
            var duration = Duration.Evaluate(context);
            if (float.IsNaN(duration)) return TimeSpan.Zero;
            return TimeSpan.FromSeconds(duration);
        }
    }

    public class DelayWithValueSecondsDouble<T> : DelayTimeWithValue<T>
        where T : unmanaged
    {
        public ValueInput<double> Duration;

        protected override TimeSpan GetDuration(ExecutionContext context)
        {
            var duration = Duration.Evaluate(context);
            if (double.IsNaN(duration)) return TimeSpan.Zero;
            return TimeSpan.FromSeconds(duration);
        }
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

        protected override TimeSpan GetDuration(ExecutionContext context)
        {
            var duration = Duration.Evaluate(context);
            if (float.IsNaN(duration)) return TimeSpan.Zero;
            return TimeSpan.FromSeconds(duration);
        }
    }

    public class DelayWithObjectSecondsDouble<T> : DelayTimeWithObject<T>
    {
        public ValueInput<double> Duration;

        protected override TimeSpan GetDuration(ExecutionContext context)
        {
            var duration = Duration.Evaluate(context);
            if (double.IsNaN(duration)) return TimeSpan.Zero;
            return TimeSpan.FromSeconds(duration);
        }
    }
}
