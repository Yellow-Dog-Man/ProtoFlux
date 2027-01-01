using BenchmarkDotNet.Attributes;
using ProtoFlux.Core;
using ProtoFlux.Core.TestNodes;
using ProtoFlux.Runtimes.Execution;

using ProtoFlux.Runtimes.Execution.Nodes;
using ProtoFlux.Runtimes.Execution.Nodes.Collections;
using ExecutionContext = ProtoFlux.Runtimes.Execution.ExecutionContext;

namespace ProtoFlux.Benchmark;

public class DefinitelyPrimeBenchmarks
{
    private List<int> allPrimesList = new(10000);
    private ValueConstant<int> maxCheckedValue;
    private ExecutionRuntime<ExecutionContext> runtime;

    [GlobalSetup]
    public void GlobalSetup()
    {
        var group = new NodeGroup("Group");
        runtime = group.AddRuntime<ExecutionRuntime<ExecutionContext>>();

        var trigger = runtime.AddNode<TestImpulseNode>();

        var from = runtime.AddNode<ValueConstant<int>>();
        from.Value = 2;

        var to = runtime.AddNode<ValueConstant<int>>();
        maxCheckedValue = to;

        var valueLoop = runtime.AddNode<RangeLoopInt>();
        trigger.Next.Target = valueLoop;
        valueLoop.Start.Source = from;
        valueLoop.End.Source = to;

        var divisor = runtime.AddNode<LocalValue<int>>();
        var divisorFloat = runtime.AddNode<TestCast_int_float>();
        divisorFloat.Input.Source = divisor;
        var divisorSquared = runtime.AddNode<TestMultiplyNode>();
        divisorSquared.A.Source = divisorFloat;
        divisorSquared.B.Source = divisorFloat;

        var value = valueLoop.Current;
        var valueFloat = runtime.AddNode<TestCast_int_float>();
        valueFloat.Input.Source = value;

        var squareCheckIsValid = runtime.AddNode<TestLessThanOrEqualNodeFloat>();
        squareCheckIsValid.A.Source = divisorSquared;
        squareCheckIsValid.B.Source = valueFloat;

        var divisorLoop = runtime.AddNode<While>();
        valueLoop.LoopIteration.Target = divisorLoop;
        divisorLoop.Condition.Source = squareCheckIsValid;

        var isPrime = runtime.AddNode<LocalValue<bool>>();

        var initialPrimeState = runtime.AddNode<ValueConstant<bool>>();
        initialPrimeState.Value = true;

        var remainder = runtime.AddNode<TestModuloNode>();
        remainder.A.Source = value;
        remainder.B.Source = divisor;
        var divisorDividesValue = runtime.AddNode<ValueEquals<int>>();
        divisorDividesValue.A.Source = remainder;
        var failedPrimeState = runtime.AddNode<ValueConstant<bool>>();
        failedPrimeState.Value = false;
        var nextPrimeState = runtime.AddNode<ValueConditional<bool>>();
        nextPrimeState.Condition.Source = divisorDividesValue;
        nextPrimeState.OnTrue.Source = failedPrimeState;
        nextPrimeState.OnFalse.Source = isPrime;

        var isPrimeLatch = runtime.AddNode<ValueWriteLatch<bool>>();
        isPrimeLatch.Variable.Target = isPrime;
        divisorLoop.LoopStart.Target = isPrimeLatch.Reset;
        isPrimeLatch.ResetValue.Source = initialPrimeState;
        divisorLoop.LoopIteration.Target = isPrimeLatch.Set;
        isPrimeLatch.SetValue.Source = nextPrimeState;

        var initialDivisor = runtime.AddNode<ValueConstant<int>>();
        initialDivisor.Value = 2;
        var resetDivisor = runtime.AddNode<ValueWrite<int>>();
        isPrimeLatch.OnReset.Target = resetDivisor;
        resetDivisor.Variable.Target = divisor;
        resetDivisor.Value.Source = initialDivisor;

        var one = runtime.AddNode<ValueConstant<int>>();
        one.Value = 1;
        var divisorPlusOne = runtime.AddNode<TestAddNodeInt>();
        divisorPlusOne.A.Source = divisor;
        divisorPlusOne.B.Source = one;
        var incrementDivisor = runtime.AddNode<ValueWrite<int>>();
        isPrimeLatch.OnSet.Target = incrementDivisor;
        incrementDivisor.Variable.Target = divisor;
        incrementDivisor.Value.Source = divisorPlusOne;

        var checkingResult = runtime.AddNode<If>();
        divisorLoop.LoopEnd.Target = checkingResult;
        checkingResult.Condition.Source = isPrime;

        var allPrimes = runtime.AddNode<ObjectConstant<IList<int>>>();
        allPrimes.Value = allPrimesList;
        var appendPrime = runtime.AddNode<AddValue<IList<int>,int>>();
        checkingResult.OnTrue.Target = appendPrime;
        appendPrime.Collection.Source = allPrimes;
        appendPrime.Element.Source = value;

        runtime.AddImpulseImport(trigger);

        runtime.Rebuild();
    }

    [Arguments(1, 10000)]
    [Arguments(10, 1000)]
    [Arguments(100, 100)]
    [Arguments(1000, 10)]
    [Arguments(10000, 1)]
    [Benchmark]
    public void DefinitelyPrimeBenchmark(int nCalls, int nIterations)
    {
        var context = new ExecutionContext();
        maxCheckedValue.Value = nIterations + 1;
        for (int i = 0; i < nCalls; i++) {
            allPrimesList.Clear();
            runtime.BeginStackFrame(context);
            runtime.ExecuteImpulseImport(0, context);
            runtime.EndStackFrame(context);
            int expectedNumberOfPrimes = nIterations switch
            {
                //Magic numbers determined using Wolfram Alpha "number of primes <={maxCheckedValue.Value}"
                1 => 1,
                10 => 5,
                100 => 26,
                1000 => 168,
                10000 => 1229,
                _ => -1
            };
            if (expectedNumberOfPrimes >= 0 && expectedNumberOfPrimes != allPrimesList.Count)
            {
                throw new InvalidOperationException($"Verification of prime number list failed! Expected {expectedNumberOfPrimes} primes, got {allPrimesList.Count} entries instead");
            }
        }
    }
}
