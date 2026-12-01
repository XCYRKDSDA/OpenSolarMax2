// 攻击范围圆环存在性同步
//
// SynchronizeAttackRangeRingPresenceSystem 按视图的点选状态同步攻击范围圆环实体的存在性。
// 它读取视图的点选状态与圆环关系索引，通过概念工厂创建圆环，通过命令缓冲区销毁多余的圆环。
//
// - 悬停带有攻击范围的天体时创建一个攻击范围圆环，创建请求携带该天体与该视图。
// - 不再指向任何天体时销毁已有的攻击范围圆环。
// - 没有攻击范围的天体被跳过。
// - 持续指向同一天体时保留已有的攻击范围圆环。

using Arch.Buffer;
using Arch.Core;
using Arch.Core.Extensions;
using OpenSolarMax.Mods.S2.Components;
using OpenSolarMax.Mods.S2.Concepts;
using OpenSolarMax.Mods.S2.Systems;
using OpenSolarMax.Mods.TestFixtures;

namespace OpenSolarMax.Mods.S2.Tests;

public class AttackRangeRingPresenceTests
{
    /// <summary>
    /// 在世界中创建一个视图实体，携带点选状态与空的圆环关系索引。点选目标为 null 表示没有指向任何天体。
    /// </summary>
    private static Entity AddView(World world, Entity? pointedEntity)
    {
        var view = world.Create();
        view.Add(
            new PointingStatus { PointedEntity = pointedEntity },
            new PointedEntityAttackRangeRing.AsView()
        );
        return view;
    }

    /// <summary>
    /// 为视图添加一个已有的攻击范围圆环，返回圆环实体。圆环通过关系实体挂到视图的关系索引上。
    /// </summary>
    private static Entity AddRing(World world, Entity view, Entity pointedEntity)
    {
        var ring = world.Create();
        var relationship = new PointedEntityAttackRangeRing(pointedEntity, ring, view);
        var relationshipEntity = world.Create(relationship);
        view.Get<PointedEntityAttackRangeRing.AsView>().Relationships[relationshipEntity] =
            relationship;
        return ring;
    }

    [Fact]
    public void 悬停带有攻击范围的天体时创建攻击范围圆环()
    {
        // 数据准备阶段，创建一个带有攻击范围的天体与一个指向该天体的视图，视图上没有圆环，
        // 并准备记录创建调用的概念工厂替身、被测系统与命令缓冲。
        var world = World.Create();
        var target = world.Create(new AttackRange { Range = 180f });
        var view = AddView(world, target);
        var factory = new RecordingConceptFactory();
        var system = new SynchronizeAttackRangeRingPresenceSystem(world, factory);
        var commandBuffer = new CommandBuffer();

        // 执行被测功能，调用一次系统更新，再回放命令缓冲使创建的实体生效。
        system.Update(commandBuffer);
        commandBuffer.Playback(world);

        // 断言概念创建调用恰好有一次。
        var call = Assert.Single(factory.Calls);
        // 断言圆环创建使用攻击范围圆环概念。
        Assert.Equal(ConceptNames.AttackRangeRing, call.Key);
        // 断言创建请求的描述是攻击范围圆环描述。
        var description = Assert.IsType<AttackRangeRingDescription>(call.Description);
        // 断言创建请求携带的天体是被悬停的天体。
        Assert.Equal(target, description.PointedEntity);
        // 断言创建请求携带的视图是该视图。
        Assert.Equal(view, description.View);
    }

    [Fact]
    public void 移开鼠标时销毁攻击范围圆环()
    {
        // 数据准备阶段，创建一个带有攻击范围的天体与一个不再指向任何天体的视图，视图上已有一个圆环，
        // 并准备记录创建调用的概念工厂替身、被测系统与命令缓冲。
        var world = World.Create();
        var target = world.Create(new AttackRange { Range = 180f });
        var view = AddView(world, null);
        var ring = AddRing(world, view, target);
        var factory = new RecordingConceptFactory();
        var system = new SynchronizeAttackRangeRingPresenceSystem(world, factory);
        var commandBuffer = new CommandBuffer();

        // 执行被测功能，调用一次系统更新，再回放命令缓冲使销毁生效。
        system.Update(commandBuffer);
        commandBuffer.Playback(world);

        // 断言已有的圆环被销毁。
        Assert.False(ring.IsAlive());
        // 断言概念创建调用列表为空。
        Assert.Empty(factory.Calls);
    }

    [Fact]
    public void 跳过没有攻击范围的天体()
    {
        // 数据准备阶段，创建一个没有攻击范围的天体与一个指向该天体的视图，视图上没有圆环，
        // 并准备记录创建调用的概念工厂替身、被测系统与命令缓冲。
        var world = World.Create();
        var target = world.Create();
        var view = AddView(world, target);
        var factory = new RecordingConceptFactory();
        var system = new SynchronizeAttackRangeRingPresenceSystem(world, factory);
        var commandBuffer = new CommandBuffer();

        // 执行被测功能，调用一次系统更新，再回放命令缓冲。
        system.Update(commandBuffer);
        commandBuffer.Playback(world);

        // 断言概念创建调用列表为空。
        Assert.Empty(factory.Calls);
    }

    [Fact]
    public void 持续悬停同一天体时保留攻击范围圆环()
    {
        // 数据准备阶段，创建一个带有攻击范围的天体与一个指向该天体的视图，视图上已有一个指向该天体的圆环，
        // 并准备记录创建调用的概念工厂替身、被测系统与命令缓冲。
        var world = World.Create();
        var target = world.Create(new AttackRange { Range = 180f });
        var view = AddView(world, target);
        var ring = AddRing(world, view, target);
        var factory = new RecordingConceptFactory();
        var system = new SynchronizeAttackRangeRingPresenceSystem(world, factory);
        var commandBuffer = new CommandBuffer();

        // 执行被测功能，调用一次系统更新，再回放命令缓冲。
        system.Update(commandBuffer);
        commandBuffer.Playback(world);

        // 断言已有的圆环保留。
        Assert.True(ring.IsAlive());
        // 断言概念创建调用列表为空。
        Assert.Empty(factory.Calls);
    }
}
