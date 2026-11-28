using System.Diagnostics;
using Arch.Buffer;
using Arch.Core;
using Arch.Core.Extensions;
using Arch.System;
using Arch.System.SourceGenerator;
using Microsoft.Xna.Framework;
using OpenSolarMax.Ecs;
using OpenSolarMax.Ecs.Concept;
using OpenSolarMax.Ecs.Systems;
using OpenSolarMax.Game.Modding;
using OpenSolarMax.Mods.Common.Components;
using OpenSolarMax.Mods.S2.Components;
using OpenSolarMax.Mods.S2.Concepts;

namespace OpenSolarMax.Mods.S2.Systems;

[SimulateSystem, LateUpdate]
[ReadCurr(typeof(InTeam.AsAffiliate))]
[ReadCurr(typeof(InTeam.AsTeam))]
[ReadCurr(typeof(CapitalOf.AsTeam))]
[ReadCurr(typeof(Garrison))]
[ReadCurr(typeof(Battlefield))]
[ReadCurr(typeof(Colonizable))]
[ReadCurr(typeof(AnchoredShipsRegistry))]
[ReadCurr(typeof(JumpingShipsRegistry))]
[ReadCurr(typeof(AbsoluteTransform))]
[ReadCurr(typeof(Ai))]
[ReadCurr(typeof(TeamPopulationRegistry))]
[ReadCurr(typeof(ReachabilityRelation))]
[ReadCurr(typeof(Reachability))]
[ReadCurr(typeof(AiValueBonus))]
[ReadCurr(typeof(ProductionCondition))]
[ReadCurr(typeof(JumpingStatus))]
[ReadCurr(typeof(AttackCooldown))]
[ReadCurr(typeof(AttackRange))]
[ReadCurr(typeof(Jumpable))]
[ReadCurr(typeof(AiTimer))]
[ReadCurr(typeof(PlanetAiTimers))]
[DelayedCalc]
public partial class EnemyAiSystem(World world, IConceptFactory factory) : IDelayedCalcSystem
{
    private static readonly Random Random = new();

    public struct PlanetInfo
    {
        public Entity Entity;

        public TimeSpan AiTimeLeft;

        public Entity Team;

        public Vector2 Position;
        public float Volume;

        /// null = 非攻击源；非 null = 攻击源及其攻击范围
        public float? AttackRange;

        /// null = 非攻击源；非 null = 攻击源及其攻击冷却时长（秒），射速 = 1 / 冷却时长
        public float? AttackCooldownSeconds;

        public int ActualFriendShips;
        public int PredictedFriendShips;

        public int ActualEnemyShips;
        public int PredictedEnemyShips;

        public bool Battle;

        public bool CanProduce;

        /// <summary>
        /// 作为出兵来源时的留守舰船数
        /// </summary>
        public int Garrison;
    }

    #region 共享工具

    /// <summary>
    /// 判断两个天体之间是否被拦截。可达性字典中不存在条目时（如关系实体当帧尚未建立）视为被拦截。
    /// </summary>
    private static bool CheckBlocked(
        PlanetInfo departure,
        PlanetInfo destination,
        Entity team,
        Dictionary<(Entity, Entity), Reachability> reachability
    ) =>
        !(
            reachability.TryGetValue((departure.Entity, destination.Entity), out var result)
            && (team == departure.Team ? result.OwnerReachable : result.NonOwnerReachable)
        );

    /// <summary>
    /// 出兵来源准入：未在战斗才允许派兵。防御/进攻段战斗中且己方占优则排除（抽兵会失守），聚兵段战斗中即排除。原版 S2 在难度 1/2 下有「teamStrength &lt; 10 的低兵力出兵来源门槛」（currentDifficulty &lt; 3 时排除），难度 3 时该门槛失效；本游戏对应难度 3，故未实现。
    /// </summary>
    private static bool IsSenderAdmissible(
        PlanetInfo info,
        Entity team,
        bool considerIncomingEnemies,
        bool requireBattleSuperiority
    )
    {
        if (!considerIncomingEnemies)
        {
            if (
                info.Battle
                && (
                    !requireBattleSuperiority
                    || info.PredictedFriendShips > info.PredictedEnemyShips
                )
            )
                return false;
            return true;
        }
        // 条件：是己方天体或预测己方强度低于敌方
        if (
            requireBattleSuperiority
            && info.Team != team
            && info.PredictedFriendShips > info.PredictedEnemyShips
        )
            return false;
        // 条件：没有敌方或预测己方强度低于敌方
        if (info.PredictedEnemyShips > 0 && info.PredictedFriendShips > info.PredictedEnemyShips)
            return false;
        return true;
    }

    /// <summary>
    /// 出兵条件：己方综合兵力是否大于目标预测敌方兵力（AllowEqual 时大于等于亦可）。
    /// </summary>
    private static bool IsStrengthGreater(int combined, int enemyStrength, bool allowEqual) =>
        allowEqual ? combined >= enemyStrength : combined > enemyStrength;

    /// <summary>
    /// 派兵数：目标预测敌方强度 × 敌方兵力系数 − 目标预测己方强度 × 己方兵力系数。
    /// </summary>
    private static int CalculateShipsToSend(
        int predictedEnemy,
        int predictedFriend,
        float enemyCoefficient,
        float allyCoefficient
    ) => (int)(predictedEnemy * enemyCoefficient - predictedFriend * allyCoefficient);

    /// <summary>
    /// 目标到己方天体几何中心的距离（带随机抖动）。
    /// </summary>
    private static double CalculateDistanceWithJitter(
        Vector2 position,
        Vector2 center,
        float jitter
    ) => Vector2.Distance(position, center) + Random.NextDouble() * jitter;

    /// <summary>
    /// 计算线段落在圆内的长度：估算舰队直线飞行途中穿过敌方炮塔攻击圆的总航程。
    /// 将线段参数化为 P(t) = start + t·(end − start)（t ∈ [0,1]），代入 |P(t) − center|² = radius² 解二次方程。
    /// </summary>
    private static float LineCircleIntersectionLength(
        Vector2 start,
        Vector2 end,
        Vector2 center,
        float radius
    )
    {
        // 退化输入早退：半径非正或线段近似零长
        var d = end - start;
        if (radius <= 0 || d.LengthSquared() <= float.Epsilon)
            return 0f;

        // 二次方程系数：|f + t·d|² = r²，其中 f = start − center
        var f = start - center;
        var a = d.LengthSquared();
        var b = 2f * Vector2.Dot(f, d);
        var c = f.LengthSquared() - radius * radius;
        var discriminant = b * b - 4f * a * c;
        var segmentLength = MathF.Sqrt(a);

        // 无实根：二次函数 |f + t·d|² − r² 恒大于 0（a > 0 开口向上），直线上所有点到圆心距离均大于半径，线段必然完全在圆外
        if (discriminant < 0)
            return 0f;

        // 有实根：交点参数与线段区间 [0,1] 取交集，交集参数差 × 线段长度即圆内航程
        var sqrtDiscriminant = MathF.Sqrt(discriminant);
        var t1 = (-b - sqrtDiscriminant) / (2f * a);
        var t2 = (-b + sqrtDiscriminant) / (2f * a);
        var tLow = MathF.Max(t1, 0f);
        var tHigh = MathF.Min(t2, 1f);
        return tHigh > tLow ? (tHigh - tLow) * segmentLength : 0f;
    }

    /// <summary>
    /// 出兵来源排序键：-(己方兵力 + (叠加最强敌方 ? 最强敌方驻留兵力 : 0))，值越小越先派兵。
    /// </summary>
    private static int CalculateSenderOrderKey(PlanetInfo info, bool addsStrongestEnemy) =>
        -(info.ActualFriendShips + (addsStrongestEnemy ? info.ActualEnemyShips : 0));

    /// <summary>
    /// 估算派兵航线上的路上损耗：物理基础 Σ(各塔危险航程 × 塔射速) ÷ 舰船速度，再乘 AI 估损系数。
    /// 系数非正时无估损；遍历所有天体信息，跳过非攻击源、己方与中立攻击实体。
    /// </summary>
    private static int EstimateRouteDamage(
        in PlanetInfo sender,
        in PlanetInfo target,
        Entity team,
        float shipSpeed,
        float coefficient,
        Dictionary<Entity, PlanetInfo> planetInfos
    )
    {
        // 系数非正时短路，保持无估损行为（Simple 预设为 0）
        if (coefficient <= 0)
            return 0;

        // 基础损失舰船数：Σ(塔内飞行时间 × 塔射速) = Σ(危险航程 ÷ 舰船速度 ÷ 冷却时长)
        var loss = 0f;
        foreach (var info in planetInfos.Values)
        {
            // 跳过非攻击源（Planet/Warp 等）、己方与中立的攻击实体
            if (
                info.AttackRange is null
                || info.AttackCooldownSeconds is null
                || info.Team == team
                || info.Team == Entity.Null
            )
                continue;
            var length = LineCircleIntersectionLength(
                sender.Position,
                target.Position,
                info.Position,
                info.AttackRange.Value
            );
            // 塔内飞行时间 × 塔射速 = 该塔造成的基础损失
            loss += length / shipSpeed / info.AttackCooldownSeconds.Value;
        }

        // 再乘 AI 行为系数，截断取整
        return (int)(loss * coefficient);
    }

    /// <summary>
    /// 已知路上损耗后，评估是否允许派兵：总兵力不足损耗或出兵天体兵力不足损耗一半时不允许。
    /// </summary>
    private static bool IsDispatchAllowedGivenDamage(
        int routeDamage,
        in PlanetInfo sender,
        in TeamPopulationRegistry populationRegistry
    )
    {
        // 总兵力不足估损时不派兵
        if (routeDamage > 0 && populationRegistry.CurrentPopulation < routeDamage)
            return false;
        // 出兵天体强度低于估损的一半时不派兵
        if (routeDamage > 0 && sender.ActualFriendShips < routeDamage * 0.5f)
            return false;
        return true;
    }

    /// <summary>
    /// 创建舰船移动请求并记录出兵来源冷却。
    /// </summary>
    private void SendShips(
        CommandBuffer commandBuffer,
        Dictionary<Entity, Dictionary<Entity, TimeSpan>> pendingPlanetCooldowns,
        Entity team,
        in PlanetInfo sender,
        in PlanetInfo target,
        int shipsToSend,
        float planetCooldownSeconds
    )
    {
        factory.Make(
            world,
            commandBuffer,
            new JumpingRequestDescription()
            {
                Departure = sender.Entity,
                Destination = target.Entity,
                Team = team,
                ExpectedNum = shipsToSend,
            }
        );
        // 原版 S2 有「充能中舰船冻结出兵冷却」的机制（Ship state==1 期间逐帧将冷却顶在难度值），本游戏未实现，冷却固定为 PlanetCooldownSeconds 秒。
        // 出兵来源冷却不直接写组件，先记入待写表，由 Update 末尾 FlushPendingPlanetCooldowns 合并写回：
        // 同一轮内多个队伍可能对同一星球派兵，若各自克隆整表入缓冲，播放时后一条会覆盖前一条，丢失先者队伍的冷却条目。
        if (!pendingPlanetCooldowns.TryGetValue(sender.Entity, out var pending))
            pendingPlanetCooldowns[sender.Entity] = pending = new Dictionary<Entity, TimeSpan>();
        pending[team] = TimeSpan.FromSeconds(planetCooldownSeconds); // TODO 随机化
    }

    #endregion

    #region 数据收集

    /// <summary>
    /// 收集全部可达性关系实体的判定结果，构建「(出发天体, 目的天体) → 可达性」局部字典
    /// </summary>
    [Query]
    [All<ReachabilityRelation, Reachability>]
    private static void CollectReachability(
        in ReachabilityRelation relationship,
        in Reachability result,
        [Data] Dictionary<(Entity, Entity), Reachability> reachability
    ) => reachability[(relationship.Departure, relationship.Destination)] = result;

    /// <summary>
    /// 统计某阵营飞行途中（已飞行距离超过 50）的舰船数
    /// </summary>
    private static int CountTravellingShips(IEnumerable<Entity> ships, Entity team)
    {
        var speed = team.Get<Jumpable>().Speed;
        return ships.Count(ship =>
        {
            var status = ship.Get<JumpingStatus>();
            return status.State == JumpingState.Travelling
                && status.Travelling.ElapsedTime * speed > 50f;
        });
    }

    /// <summary>
    /// 预测某天体周边敌方阵营的兵力：敌方各阵营锚定舰船数与在途舰船数之和，若天体属于该阵营且可生产则加成 25%
    /// </summary>
    public static int PredictEnemyShips(
        in AnchoredShipsRegistry anchoredShipsRegistry,
        in JumpingShipsRegistry jumpingShipsRegistry,
        Entity team,
        Entity bodyTeam,
        bool canProduce
    )
    {
        // lambda 内无法捕获 in 参数，转存为局部变量
        var incomingShips = jumpingShipsRegistry.IncomingShips;

        return anchoredShipsRegistry
            .Ships.Where(group => group.Key != team)
            .Select(group =>
            {
                var incoming = CountTravellingShips(incomingShips[group.Key], group.Key);
                var strength = group.Count() + incoming;
                if (canProduce && bodyTeam == group.Key)
                    strength = (int)(strength * 1.25f);
                return strength;
            })
            .DefaultIfEmpty(0)
            .Max();
    }

    [Query]
    [All<
        InTeam.AsAffiliate,
        Battlefield,
        Colonizable,
        AnchoredShipsRegistry,
        JumpingShipsRegistry,
        AbsoluteTransform,
        PlanetAiTimers,
        Garrison
    >]
    private static void CollectPlanetInfo(
        Entity planet,
        in InTeam.AsAffiliate asAffiliate,
        in Battlefield battlefield,
        in Colonizable colonizable,
        in AnchoredShipsRegistry anchoredShipsRegistry,
        in JumpingShipsRegistry jumpingShipsRegistry,
        in AbsoluteTransform absoluteTransform,
        in PlanetAiTimers planetAiTimers,
        in Garrison garrison,
        [Data] Entity team,
        [Data] Dictionary<Entity, PlanetInfo> planetInfos
    )
    {
        // 在途舰队注册表（lambda 内无法捕获 in 参数，转存为局部变量）
        var incomingShips = jumpingShipsRegistry.IncomingShips;

        var bodyTeam = asAffiliate.Relationship is null
            ? Entity.Null
            : asAffiliate.Relationship.Value.Copy.Team;
        var canProduce = planet.Has<ProductionCondition>();

        // 己方在途含 Charging（充能中）舰船，S2 仅计飞行中（state==3）；
        // 本游戏跳跃系统比 S2 多一个充能阶段，此处口径略宽，属有意保留的已知偏差，影响极小
        var friendStrength =
            anchoredShipsRegistry.Ships[team].Count() + incomingShips[team].Count();
        if (canProduce && bodyTeam == team)
            friendStrength = (int)(friendStrength * 1.25f);

        planetInfos.Add(
            planet,
            new PlanetInfo()
            {
                Entity = planet,
                AiTimeLeft = planetAiTimers.TimeLeft[team],
                Team = bodyTeam,
                Position =
                {
                    X = absoluteTransform.Translation.X,
                    Y = absoluteTransform.Translation.Y,
                },
                Volume = colonizable.Volume,
                ActualFriendShips = anchoredShipsRegistry.Ships[team].Count(),
                PredictedFriendShips = friendStrength,
                ActualEnemyShips = anchoredShipsRegistry
                    .Ships.Where(g => g.Key != team)
                    .Select(g => g.Count())
                    .DefaultIfEmpty(0)
                    .Max(),
                PredictedEnemyShips = PredictEnemyShips(
                    in anchoredShipsRegistry,
                    in jumpingShipsRegistry,
                    team,
                    bodyTeam,
                    canProduce
                ),
                Battle = battlefield.FrontlineDamage.Count > 0,
                CanProduce = canProduce,
                Garrison = garrison.Ships,
                AttackRange = planet.Has<AttackRange>() ? planet.Get<AttackRange>().Range : null,
                AttackCooldownSeconds = planet.Has<AttackCooldown>()
                    ? (float?)planet.Get<AttackCooldown>().Duration.TotalSeconds
                    : null,
            }
        );
    }

    #endregion

    #region 防御

    /// <summary>
    /// 寻找目标防守星球：按防守价值排序。
    /// </summary>
    private static List<PlanetInfo> ExtractDefendTargets(
        Dictionary<Entity, PlanetInfo> planetInfos,
        Entity team,
        Vector2 friendPlanetsCenter,
        AiDefenseParameters defense
    )
    {
        return planetInfos
            .Values.Where(info =>
            {
                // 条件1：为己方天体或有己方飞船（包括飞行中的）
                if (info.Team != team && info.PredictedFriendShips == 0)
                    return false;
                // 条件2：有敌方
                if (info.PredictedEnemyShips == 0)
                    return false;
                // 条件3：排除己方强度高于敌方 × 敌方兵力系数的安全天体（己方足够强，无需防守）
                if (info.PredictedFriendShips > info.PredictedEnemyShips * defense.EnemyCoefficient)
                    return false;
                return true;
            })
            .OrderBy(info =>
                CalculateDistanceWithJitter(
                    info.Position,
                    friendPlanetsCenter,
                    defense.DistanceJitter
                ) + (info.PredictedFriendShips - info.PredictedEnemyShips)
            )
            .ToList();
    }

    /// <summary>
    /// 寻找可出兵防御的天体：按己方兵力从多到少排序。
    /// </summary>
    private static List<PlanetInfo> ExtractDefendSenders(
        Dictionary<Entity, PlanetInfo> planetInfos,
        Entity team,
        AiDefenseParameters defense,
        Entity? capital
    )
    {
        return planetInfos
            .Values.Where(info =>
            {
                // 基本条件：该天体己方 AI 冷却为 0 且该天体己方强度不为 0
                if (info.AiTimeLeft > TimeSpan.Zero || info.ActualFriendShips <= 0)
                    return false;
                // 首府交战中不作为出兵来源
                if (info.Entity == capital && info.Battle)
                    return false;
                // 出兵来源准入：未在战斗才允许派兵，战斗中且己方占优则排除（抽兵会失守）
                return IsSenderAdmissible(
                    info,
                    team,
                    defense.ConsiderIncomingEnemies,
                    requireBattleSuperiority: true
                );
            })
            .OrderBy(info => CalculateSenderOrderKey(info, addsStrongestEnemy: false))
            .ToList();
    }

    /// <summary>
    /// 防御：寻找目标防守星球并尝试派兵，派兵成功返回 true。
    /// </summary>
    private bool TryDispatchDefense(
        Entity team,
        in Ai ai,
        Entity? capital,
        Dictionary<Entity, PlanetInfo> planetInfos,
        Vector2 friendPlanetsCenter,
        in TeamPopulationRegistry populationRegistry,
        CommandBuffer commandBuffer,
        Dictionary<Entity, Dictionary<Entity, TimeSpan>> pendingPlanetCooldowns,
        Dictionary<(Entity, Entity), Reachability> reachability
    )
    {
        // 寻找目标防守星球
        var defendTargets = ExtractDefendTargets(
            planetInfos,
            team,
            friendPlanetsCenter,
            ai.Defense
        );
        // 寻找可出兵防御的天体
        var defendSenders = ExtractDefendSenders(planetInfos, team, ai.Defense, capital);

        foreach (var target in defendTargets)
        {
            foreach (var sender in defendSenders)
            {
                // 出兵天体和目标天体不为同一个，且二者之间没有被拦截
                if (
                    sender.Entity == target.Entity
                    || CheckBlocked(sender, target, team, reachability)
                )
                    continue;
                // 出兵天体和目标天体的己方综合兵力须达到目标预测敌方兵力
                var combined = sender.ActualFriendShips + target.PredictedFriendShips;
                if (!IsStrengthGreater(combined, target.PredictedEnemyShips, ai.Defense.AllowEqual))
                    continue;

                // 飞船数：目标预测敌方强度 × 敌方兵力系数 − 目标预测己方强度 × 己方兵力系数
                var shipsToSend = CalculateShipsToSend(
                    target.PredictedEnemyShips,
                    target.PredictedFriendShips,
                    ai.Defense.EnemyCoefficient,
                    ai.Defense.AllyCoefficient
                );
                // 加上路上损耗，损耗过大时放弃
                var routeDamage = EstimateRouteDamage(
                    in sender,
                    in target,
                    team,
                    world.Get<Jumpable>(team).Speed,
                    ai.Defense.DamageEstimateCoefficient,
                    planetInfos
                );
                shipsToSend += routeDamage;
                if (!IsDispatchAllowedGivenDamage(routeDamage, in sender, in populationRegistry))
                    continue;
                // 出兵来源的留守驻军不许派出，派兵数不超过「驻留兵力 − 留守数」
                shipsToSend = Math.Min(shipsToSend, sender.ActualFriendShips - sender.Garrison);
                // 飞船数为零或负值时跳过该组合，继续尝试后续组合
                if (shipsToSend <= 0)
                    continue;

                // 创建舰船移动请求并记录出兵冷却
                SendShips(
                    commandBuffer,
                    pendingPlanetCooldowns,
                    team,
                    in sender,
                    in target,
                    shipsToSend,
                    ai.PlanetCooldownSeconds
                );
                return true;
            }
        }
        return false;
    }

    #endregion

    #region 进攻

    /// <summary>
    /// 寻找可进攻的天体：按进攻价值排序。
    /// </summary>
    private static List<PlanetInfo> ExtractAttackTargets(
        Dictionary<Entity, PlanetInfo> planetInfos,
        Entity team,
        Vector2 friendPlanetsCenter,
        AiAttackParameters attack
    )
    {
        return planetInfos
            .Values.Where(info =>
            {
                // 基本条件：不为己方天体
                if (info.Team == team)
                    return false;
                // 条件：排除已占据且兵力充足的天体（ExclusionScopeNeutralOnly 时仅限中立）
                if (
                    info.PredictedEnemyShips == 0
                    && info.PredictedFriendShips > info.Volume * attack.ExclusionThresholdMultiplier
                    && (attack.ExclusionScopeNeutralOnly ? info.Team == Entity.Null : true)
                )
                    return false;
                // 条件：敌方不足己方一半不打（ExcludeWeakEnemy）
                if (
                    attack.ExcludeWeakEnemy
                    && info.PredictedEnemyShips > 0
                    && info.PredictedFriendShips * 0.5 > info.PredictedEnemyShips
                )
                    return false;
                return true;
            })
            .OrderBy(info =>
                CalculateDistanceWithJitter(
                    info.Position,
                    friendPlanetsCenter,
                    attack.DistanceJitter
                ) + (info.PredictedEnemyShips - info.PredictedFriendShips)
            )
            .ToList();
    }

    /// <summary>
    /// 寻找可出兵进攻的天体：按己方兵力从多到少排序。
    /// </summary>
    private static List<PlanetInfo> ExtractAttackSenders(
        Dictionary<Entity, PlanetInfo> planetInfos,
        Entity team,
        AiAttackParameters attack,
        Entity? capital
    )
    {
        return planetInfos
            .Values.Where(info =>
            {
                // 基本条件：该天体己方 AI 冷却为 0 且该天体己方强度不为 0
                if (info.AiTimeLeft > TimeSpan.Zero || info.ActualFriendShips <= 0)
                    return false;
                // 首府交战中不作为出兵来源
                if (info.Entity == capital && info.Battle)
                    return false;
                // 条件：排除锁星中的天体
                if (info.PredictedEnemyShips == 0 && info.Team != team)
                    return false;
                // 出兵来源准入：未在战斗才允许派兵，战斗中且己方占优则排除（抽兵会失守）
                return IsSenderAdmissible(
                    info,
                    team,
                    attack.ConsiderIncomingEnemies,
                    requireBattleSuperiority: true
                );
            })
            .OrderBy(info => CalculateSenderOrderKey(info, addsStrongestEnemy: false))
            .ToList();
    }

    /// <summary>
    /// 进攻：出兵来源受威胁时决定是否派出全部兵力。
    /// </summary>
    private static int ApplyAllOutPriority(
        int shipsToSend,
        in PlanetInfo sender,
        in PlanetInfo target,
        AiAttackParameters attack
    )
    {
        // 出兵来源受威胁（预测敌方强度大于己方）时派出全部兵力
        var threatened = sender.PredictedEnemyShips > sender.PredictedFriendShips;
        if (attack.AllOutPriority == AiAllOutPriority.AllOutFirst)
        {
            // 先按下限派兵，受威胁时改为派出全部兵力（全出覆盖下限）
            if (shipsToSend < target.Volume * attack.LowerBoundMultiplier)
                shipsToSend = (int)(target.Volume * attack.LowerBoundMultiplier);
            if (threatened)
                shipsToSend = sender.ActualFriendShips;
        }
        else // LowerBoundFirst：先判断全出再按下限保证（下限覆盖全出）
        {
            if (threatened)
                shipsToSend = sender.ActualFriendShips;
            if (shipsToSend < target.Volume * attack.LowerBoundMultiplier)
                shipsToSend = (int)(target.Volume * attack.LowerBoundMultiplier);
        }
        return shipsToSend;
    }

    /// <summary>
    /// 进攻：寻找可进攻的天体并尝试派兵，派兵成功返回 true。
    /// </summary>
    private bool TryDispatchAttack(
        Entity team,
        in Ai ai,
        Entity? capital,
        Dictionary<Entity, PlanetInfo> planetInfos,
        Vector2 friendPlanetsCenter,
        in TeamPopulationRegistry populationRegistry,
        CommandBuffer commandBuffer,
        Dictionary<Entity, Dictionary<Entity, TimeSpan>> pendingPlanetCooldowns,
        Dictionary<(Entity, Entity), Reachability> reachability
    )
    {
        // 寻找可进攻的天体
        var attackTargets = ExtractAttackTargets(planetInfos, team, friendPlanetsCenter, ai.Attack);
        // 寻找可出兵进攻的天体
        var attackSenders = ExtractAttackSenders(planetInfos, team, ai.Attack, capital);

        foreach (var target in attackTargets)
        {
            foreach (var sender in attackSenders)
            {
                // 出兵天体和目标天体不为同一个，且二者之间没有被拦截
                if (
                    sender.Entity == target.Entity
                    || CheckBlocked(sender, target, team, reachability)
                )
                    continue;
                // 出兵天体和目标天体的己方综合兵力须达到目标预测敌方兵力
                var combined = sender.ActualFriendShips + target.PredictedFriendShips;
                if (!IsStrengthGreater(combined, target.PredictedEnemyShips, ai.Attack.AllowEqual))
                    continue;

                // 基本飞船数：目标预测敌方强度 × 敌方兵力系数 − 目标预测己方强度 × 己方兵力系数
                var shipsToSend = CalculateShipsToSend(
                    target.PredictedEnemyShips,
                    target.PredictedFriendShips,
                    ai.Attack.EnemyCoefficient,
                    ai.Attack.AllyCoefficient
                );
                // 出兵来源受威胁时决定是否派出全部兵力
                shipsToSend = ApplyAllOutPriority(shipsToSend, in sender, in target, ai.Attack);
                // 加上路上损耗，损耗过大时放弃
                var routeDamage = EstimateRouteDamage(
                    in sender,
                    in target,
                    team,
                    world.Get<Jumpable>(team).Speed,
                    ai.Attack.DamageEstimateCoefficient,
                    planetInfos
                );
                shipsToSend += routeDamage;
                if (!IsDispatchAllowedGivenDamage(routeDamage, in sender, in populationRegistry))
                    continue;
                // 出兵来源的留守驻军不许派出，派兵数不超过「驻留兵力 − 留守数」
                shipsToSend = Math.Min(shipsToSend, sender.ActualFriendShips - sender.Garrison);
                // 飞船数为零或负值时跳过该组合，继续尝试后续组合
                if (shipsToSend <= 0)
                    continue;

                // 创建舰船移动请求并记录出兵冷却
                SendShips(
                    commandBuffer,
                    pendingPlanetCooldowns,
                    team,
                    in sender,
                    in target,
                    shipsToSend,
                    ai.PlanetCooldownSeconds
                );
                return true;
            }
        }
        return false;
    }

    #endregion

    #region 聚兵

    /// <summary>
    /// 计算各天体的聚兵价值：可达目标中非己方或有敌情的数量的负数（传送门目标再减价值加成），值越小越优先作为目标。
    /// </summary>
    private static Dictionary<Entity, int> CalculateGatherValues(
        Dictionary<Entity, PlanetInfo> planetInfos,
        Entity team,
        Dictionary<(Entity, Entity), Reachability> reachability
    )
    {
        return planetInfos.ToDictionary(
            pair => pair.Key,
            pair =>
            {
                var isOwner = team == planetInfos[pair.Key].Team;
                var value = -planetInfos.Values.Count(target =>
                {
                    if (target.Entity == pair.Key)
                        return false;
                    if (target.Team == team && target.PredictedEnemyShips <= 0)
                        return false;

                    var result = reachability[(pair.Key, target.Entity)];
                    return isOwner ? result.OwnerReachable : result.NonOwnerReachable;
                });
                if (pair.Key.Has<AiValueBonus>())
                    value -= pair.Key.Get<AiValueBonus>().Value;
                return value;
            }
        );
    }

    /// <summary>
    /// 寻找可出兵聚兵的天体：按己方兵力（可叠加最强敌方）从多到少排序。
    /// </summary>
    private static List<PlanetInfo> ExtractGatherSenders(
        Dictionary<Entity, PlanetInfo> planetInfos,
        Entity team,
        AiGatherParameters gather,
        Entity? capital
    )
    {
        return planetInfos
            .Values.Where(info =>
            {
                // 条件：仅己方出兵来源（OwnTeamSendersOnly）
                if (gather.OwnTeamSendersOnly && info.Team != team)
                    return false;
                // 条件：没在锁星（非仅己方出兵来源时启用）
                if (
                    !gather.OwnTeamSendersOnly
                    && info.Team != team
                    && info is { PredictedEnemyShips: 0, ActualFriendShips: > 0 }
                )
                    return false;
                // 首府交战中不作为出兵来源
                if (info.Entity == capital && info.Battle)
                    return false;
                // 出兵来源准入：未在战斗才允许派兵，战斗中则排除
                return IsSenderAdmissible(
                    info,
                    team,
                    gather.ConsiderIncomingEnemies,
                    requireBattleSuperiority: false
                );
            })
            .OrderBy(info => CalculateSenderOrderKey(info, gather.SortAddsStrongestEnemy))
            .ToList();
    }

    /// <summary>
    /// 聚兵：计算各天体价值并尝试派兵，派兵成功返回 true。
    /// </summary>
    private bool TryDispatchGather(
        Entity team,
        in Ai ai,
        Entity? capital,
        Dictionary<Entity, PlanetInfo> planetInfos,
        in TeamPopulationRegistry populationRegistry,
        CommandBuffer commandBuffer,
        Dictionary<Entity, Dictionary<Entity, TimeSpan>> pendingPlanetCooldowns,
        Dictionary<(Entity, Entity), Reachability> reachability
    )
    {
        // 计算各天体的聚兵价值
        var gatherValues = CalculateGatherValues(planetInfos, team, reachability);
        // 寻找可出兵聚兵的天体
        var gatherSenders = ExtractGatherSenders(planetInfos, team, ai.Gather, capital);
        // 聚兵目标按价值升序排序
        var gatherTargets = planetInfos.Values.OrderBy(t => gatherValues[t.Entity]).ToList();
        foreach (var target in gatherTargets)
        {
            foreach (var sender in gatherSenders)
            {
                // 出兵天体和目标天体不为同一个，且二者之间没有被拦截
                if (
                    sender.Entity == target.Entity
                    || CheckBlocked(sender, target, team, reachability)
                )
                    continue;
                // 目标天体价值高于出兵天体价值才派兵
                if (gatherValues[target.Entity] >= gatherValues[sender.Entity])
                    continue;

                // 派出全部飞船
                var shipsToSend = sender.ActualFriendShips;
                // 加上路上损耗，损耗过大时放弃
                var routeDamage = EstimateRouteDamage(
                    in sender,
                    in target,
                    team,
                    world.Get<Jumpable>(team).Speed,
                    ai.Gather.DamageEstimateCoefficient,
                    planetInfos
                );
                shipsToSend += routeDamage;
                if (!IsDispatchAllowedGivenDamage(routeDamage, in sender, in populationRegistry))
                    continue;
                // 出兵来源的留守驻军不许派出，派兵数不超过「驻留兵力 − 留守数」
                shipsToSend = Math.Min(shipsToSend, sender.ActualFriendShips - sender.Garrison);
                // 飞船数为零或负值时跳过该组合，继续尝试后续组合
                if (shipsToSend <= 0)
                    continue;

                // 创建舰船移动请求并记录出兵冷却
                SendShips(
                    commandBuffer,
                    pendingPlanetCooldowns,
                    team,
                    in sender,
                    in target,
                    shipsToSend,
                    ai.PlanetCooldownSeconds
                );
                return true;
            }
        }
        return false;
    }

    #endregion

    #region 首府回防

    /// <summary>
    /// 首府回防：目标只有首府，派兵量按进攻参数计算——对齐原版 Final AI：它只有一个派兵循环，
    /// 首府规则仅替换目标列表。
    /// </summary>
    private bool TryDefendCapital(
        Entity team,
        in Ai ai,
        Entity? capital,
        in PlanetInfo target,
        Dictionary<Entity, PlanetInfo> planetInfos,
        in TeamPopulationRegistry populationRegistry,
        CommandBuffer commandBuffer,
        Dictionary<Entity, Dictionary<Entity, TimeSpan>> pendingPlanetCooldowns,
        Dictionary<(Entity, Entity), Reachability> reachability
    )
    {
        // 寻找可出兵回防的天体
        var senders = ExtractAttackSenders(planetInfos, team, ai.Attack, capital);

        foreach (var sender in senders)
        {
            // 出兵天体和目标天体不为同一个，且二者之间没有被拦截
            if (sender.Entity == target.Entity || CheckBlocked(sender, target, team, reachability))
                continue;
            // 出兵天体和目标天体的己方综合兵力须达到目标预测敌方兵力
            var combined = sender.ActualFriendShips + target.PredictedFriendShips;
            if (!IsStrengthGreater(combined, target.PredictedEnemyShips, ai.Attack.AllowEqual))
                continue;

            // 基本飞船数：目标预测敌方强度 × 敌方兵力系数 − 目标预测己方强度 × 己方兵力系数
            var shipsToSend = CalculateShipsToSend(
                target.PredictedEnemyShips,
                target.PredictedFriendShips,
                ai.Attack.EnemyCoefficient,
                ai.Attack.AllyCoefficient
            );
            // 出兵来源受威胁时决定是否派出全部兵力
            shipsToSend = ApplyAllOutPriority(shipsToSend, in sender, in target, ai.Attack);
            // 加上路上损耗，损耗过大时放弃
            var routeDamage = EstimateRouteDamage(
                in sender,
                in target,
                team,
                world.Get<Jumpable>(team).Speed,
                ai.Attack.DamageEstimateCoefficient,
                planetInfos
            );
            shipsToSend += routeDamage;
            if (!IsDispatchAllowedGivenDamage(routeDamage, in sender, in populationRegistry))
                continue;
            // 出兵来源的留守驻军不许派出，派兵数不超过「驻留兵力 − 留守数」
            shipsToSend = Math.Min(shipsToSend, sender.ActualFriendShips - sender.Garrison);
            // 飞船数为零或负值时跳过该组合，继续尝试后续组合
            if (shipsToSend <= 0)
                continue;

            // 创建舰船移动请求并记录出兵冷却
            SendShips(
                commandBuffer,
                pendingPlanetCooldowns,
                team,
                in sender,
                in target,
                shipsToSend,
                ai.PlanetCooldownSeconds
            );
            return true;
        }
        return false;
    }

    #endregion

    #region 决策编排

    /// <summary>
    /// 决策节奏：冷却未到返回 false，否则按预设节奏重置冷却并返回 true。
    /// </summary>
    private static bool TryAdvanceTimer(
        in Ai ai,
        in AiTimer timer,
        Entity entity,
        CommandBuffer commandBuffer
    )
    {
        if (timer.TimeLeft > TimeSpan.Zero)
            return false;
        var jitterFactor =
            ai.JitterMinFactor + Random.NextDouble() * (ai.JitterMaxFactor - ai.JitterMinFactor);
        // AI 决策节奏的冷却重置经命令缓冲延迟生效：延迟至不动点播放阶段写回，
        // 保证本轮迭代内读者仍看到冷却过期的旧值，并防止下一轮迭代重复触发入缓冲
        commandBuffer.Set(
            entity,
            timer with
            {
                TimeLeft = TimeSpan.FromSeconds(ai.ActionIntervalSeconds * jitterFactor),
            }
        );
        return true;
    }

    /// <summary>
    /// 挂机检查：人口上限为 0 且总兵力低于阈值时挂机。
    /// </summary>
    private static bool CheckIdle(in Ai ai, in TeamPopulationRegistry populationRegistry) =>
        ai.IdleCheckEnabled
        && populationRegistry is { PopulationLimit: 0 }
        && populationRegistry.CurrentPopulation < ai.IdlePopulationThreshold;

    /// <summary>
    /// 计算己方天体几何中心；己方无天体时返回 false。
    /// </summary>
    private static bool TryComputeFriendPlanetsCenter(
        Dictionary<Entity, PlanetInfo> planetInfos,
        Entity team,
        out Vector2 center
    )
    {
        var friendPlanets = planetInfos.Values.Where(info => info.Team == team).ToList();
        if (friendPlanets.Count == 0)
        {
            center = default;
            return false;
        }
        center =
            friendPlanets.Select(info => info.Position).Aggregate(Vector2.Zero, (v1, v2) => v1 + v2)
            / friendPlanets.Count;
        return true;
    }

    [Query]
    [All<Ai, InTeam.AsTeam, CapitalOf.AsTeam, AiTimer>]
    private void Execute(
        Entity team,
        in Ai ai,
        in AiTimer timer,
        in CapitalOf.AsTeam asCapital,
        [Data] CommandBuffer commandBuffer,
        [Data] Dictionary<Entity, Dictionary<Entity, TimeSpan>> pendingPlanetCooldowns,
        [Data] Dictionary<(Entity, Entity), Reachability> reachability
    )
    {
        // 决策节奏：冷却未到则跳过本次决策
        if (!TryAdvanceTimer(in ai, in timer, team, commandBuffer))
            return;

        // 统计星球信息
        var planetInfos = new Dictionary<Entity, PlanetInfo>();
        CollectPlanetInfoQuery(world, team, planetInfos);

        // 本队首府：由独占关系索引直接给出，无首府时为 null
        Entity? capital = asCapital.Relationship is { } capitalRelation
            ? capitalRelation.Copy.Capital
            : null;

        // 挂机检查：启用挂机且人口上限为 0、总飞船数低于阈值时挂机
        ref readonly var populationRegistry = ref team.Get<TeamPopulationRegistry>();
        if (CheckIdle(in ai, in populationRegistry))
            return;

        // 计算己方天体几何中心；己方无天体时无法决策
        if (!TryComputeFriendPlanetsCenter(planetInfos, team, out var friendPlanetsCenter))
            return;

        // 首府必须是本局关卡中的天体，否则说明关卡声明有误
        Debug.Assert(capital is null || planetInfos.ContainsKey(capital.Value), "首府不是天体");

        // 首府回防：首府有敌情时本轮只回防首府，派不出援军也不回退到常规决策。
        // 回防只由首府关系的存在决定，不受 DefenseEnabled/AttackEnabled/GatherEnabled 控制：
        // 它是防守行为，挂在进攻开关下讲不通；另设开关则与「声明了首府即启用」的设计重复
        if (
            capital is not null
            && planetInfos.TryGetValue(capital.Value, out var threatenedCapital)
            && threatenedCapital.PredictedEnemyShips > 0
        )
        {
            TryDefendCapital(
                team,
                in ai,
                capital,
                in threatenedCapital,
                planetInfos,
                in populationRegistry,
                commandBuffer,
                pendingPlanetCooldowns,
                reachability
            );
            return;
        }

        // 依次尝试防御、进攻、聚兵，任一阶段派出舰队即结束本轮
        if (
            ai.DefenseEnabled
            && TryDispatchDefense(
                team,
                in ai,
                capital,
                planetInfos,
                friendPlanetsCenter,
                in populationRegistry,
                commandBuffer,
                pendingPlanetCooldowns,
                reachability
            )
        )
            return;
        if (
            ai.AttackEnabled
            && TryDispatchAttack(
                team,
                in ai,
                capital,
                planetInfos,
                friendPlanetsCenter,
                in populationRegistry,
                commandBuffer,
                pendingPlanetCooldowns,
                reachability
            )
        )
            return;
        if (
            ai.GatherEnabled
            && TryDispatchGather(
                team,
                in ai,
                capital,
                planetInfos,
                in populationRegistry,
                commandBuffer,
                pendingPlanetCooldowns,
                reachability
            )
        )
            return;
    }

    #endregion

    public void Update(CommandBuffer commandBuffer)
    {
        // 局部可达性字典。每帧从全部可达性关系收集一次，供本轮所有决策查询，避免频繁遍历
        var reachability = new Dictionary<(Entity, Entity), Reachability>();
        CollectReachabilityQuery(world, reachability);

        // 本轮调用内待写回的出兵冷却（星球 → 队伍 → 冷却）：经 [Data] 传入查询、由 SendShips 记录，
        // 查询结束后合并写回命令缓冲。生命周期仅限本次调用，不引入跨调用的外部状态。
        var pendingPlanetCooldowns = new Dictionary<Entity, Dictionary<Entity, TimeSpan>>();
        ExecuteQuery(world, commandBuffer, pendingPlanetCooldowns, reachability);
        FlushPendingPlanetCooldowns(pendingPlanetCooldowns, commandBuffer);
    }

    /// <summary>
    /// 将本轮收集的出兵冷却合并写回命令缓冲：每个星球只克隆一次活动冷却表、合并全部队伍的待写条目后整表入缓冲一次。
    /// 延迟至不动点播放阶段生效，迭代内读者仍看到重置前的冷却值；多队伍对同一星球派兵时条目互不覆盖。
    /// </summary>
    private static void FlushPendingPlanetCooldowns(
        Dictionary<Entity, Dictionary<Entity, TimeSpan>> pendingPlanetCooldowns,
        CommandBuffer commandBuffer
    )
    {
        foreach (var (planet, pending) in pendingPlanetCooldowns)
        {
            var timers = planet.Get<PlanetAiTimers>();
            var timeLeft = new Dictionary<Entity, TimeSpan>(timers.TimeLeft);
            foreach (var (team, cooldown) in pending)
                timeLeft[team] = cooldown;
            commandBuffer.Set(planet, timers with { TimeLeft = timeLeft });
        }
    }
}
