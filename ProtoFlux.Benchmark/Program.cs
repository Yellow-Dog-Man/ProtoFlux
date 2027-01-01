using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Running;

namespace ProtoFlux.Benchmark
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var config = DefaultConfig.Instance;
            //var summary = BenchmarkRunner.Run<ValidationBenchmarks>(config, args);
            //var summary = BenchmarkRunner.Run<ParasiticWriteBenchmarks>(config, args);

            //Use this to select benchmarks from the console:
            var summaries = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
        }
    }
}