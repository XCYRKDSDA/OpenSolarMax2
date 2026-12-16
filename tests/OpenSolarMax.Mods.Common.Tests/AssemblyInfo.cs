using OpenSolarMax.Game.TestFixtures;
using Xunit;
using Xunit.v3;

[assembly: AssemblyFixture(typeof(GraphicsDeviceFixture))]
// 共享图形设备的状态不隔离，渲染测试一律串行；
// Arch.World 的 ComponentRegistry 和 Arch.System.SourceGenerator 生成的代码也不是线程安全的，也需要串行
[assembly: Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]
