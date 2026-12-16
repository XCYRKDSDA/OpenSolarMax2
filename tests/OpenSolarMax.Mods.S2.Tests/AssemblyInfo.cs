using Xunit.Sdk;
using Xunit.v3;

// Arch.World 的 ComponentRegistry 和 Arch.System.SourceGenerator 生成的代码不是线程安全的，需要串行
[assembly: Parallelization(Mode = ParallelMode.None)]
