using System.Collections.Generic;
using cfg.Enum;
using QFramework;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// 挂在建筑prefab上：进图时按crowd表判定该不该出人、出哪种心情。
// 建筑不建表，纯prefab模型，所以"这个建筑关联哪几行crowd"由这里在Inspector里填crowdIds。
//
// 判定规则：逐行查crowd的unlockCondition，收集全部通过的行，取id最大的那一行来显示。
//   （填表时约定同一建筑同一时刻只会有一行满足，largest-id只是多行都过时的兜底。）
//
// 表现层：crowdRoot下预先摆好若干emoji和若干people（位置由emojiRoot1/2/3、peopleRoot1/2/3锚点控），
//   每个都是带SpriteRenderer+Animator的物体。满足条件时点亮前N个、各播对应动画，不满足整体隐藏。
//   emoji按crowd的StatusEmoji(心情)播、people按StatusPeople(动作)播——两套枚举各一张clip路径表。
//   不同建筑的同一心情/动作共用同一张图，所以按Status而非name。clip用Resources.Load，加载不到写LogError。
//   动画用AnimationClipPlayable直接播（不做Animator Controller/状态机），循环靠clip自己的Loop Time。
//   为了错落有致：每个激活物体SetTime一个不同的起始时间（按序号在一个循环内均匀铺开）。
//   播clip仍需Animator组件（sprite换帧clip只能走Animator，legacy不支持），没有会自动补、不用挂Controller。
[DisallowMultipleComponent]
public class BuildingCrowd : MonoBehaviour, IController
{
    // emoji心情→clip在Resources下的路径（Resources根起算、不带扩展名）。硬连就在这一处。
    // TODO 把路径换成你实际的emoji clip路径
    private static readonly Dictionary<CrowdStatus, string> EmojiClipPaths
        = new Dictionary<CrowdStatus, string>
        {
            { CrowdStatus.Exciting, "Sprites/crowdAnimation/emo_happyLeft" },
            { CrowdStatus.Worry,    "Sprites/crowdAnimation/emo_worryLeft" },
            { CrowdStatus.Talking,  "Sprites/crowdAnimation/emo_talkingLeft" },
        };

    // people动作→clip在Resources下的路径。
    // TODO 把路径换成你实际的people clip路径
    private static readonly Dictionary<CrowdAction, string> PeopleClipPaths
        = new Dictionary<CrowdAction, string>
        {
            { CrowdAction.Jumping, "Sprites/crowdAnimation/people_jumping" },
            { CrowdAction.Talking, "Sprites/crowdAnimation/people_talking" },
        };

    // ResolveCount暂时返回它=点亮所有已摆放的锚点。将来接数据后这里会返回真实数量。
    private const int ShowAllAnchors = int.MaxValue;

    [Tooltip("这个建筑关联的crowd配置id，可多填；多行同时满足时取id最大的一行。填完看下方name预览确认连对")]
    [SerializeField] private List<int> crowdIds = new List<int>();

    [Tooltip("人群表现层：满足条件时激活并播动画，不满足时整体隐藏")]
    [SerializeField] private GameObject crowdRoot;

    [Tooltip("emoji位置锚点，预先摆好emoji物体后把emojiRoot1/2/3拖进来；按序号点亮前N个")]
    [SerializeField] private List<Transform> emojiAnchors = new List<Transform>();

    [Tooltip("people位置锚点，预先摆好people物体后把peopleRoot1/2/3拖进来；按序号点亮前N个")]
    [SerializeField] private List<Transform> peopleAnchors = new List<Transform>();

    // 一个graph挂所有激活物体的output，手动生命周期：换crowd前、OnDestroy时整体Destroy
    private PlayableGraph _graph;

    public IArchitecture GetArchitecture() => Global.Interface;

    // 地图prefab每次进图都是重新Instantiate的，所以Start正好等于"玩家进入本地图"。
    // 放Start不放Awake：确保各System/表在这一帧都已就绪
    private void Start()
    {
        Refresh();
    }

    // Playables图是手动生命周期，物体销毁(切图卸旧图)时必须拆掉，否则泄漏
    private void OnDestroy()
    {
        StopAll();
    }

    // 也暴露出来：若以后建筑改成跨图常驻、不随切图重建，可由地图流程手动调一次
    public void Refresh()
    {
        var winner = PickCrowd();

        if (winner == null)
        {
            StopAll();
            if (crowdRoot != null) crowdRoot.SetActive(false);
            return;
        }

        if (crowdRoot != null) crowdRoot.SetActive(true);
        PlayCrowd(winner);
    }

    // 逐行判条件，取通过里id最大的一行；都不过返回null
    private cfg.Data.CrowdConfig PickCrowd()
    {
        var conditionSystem = this.GetSystem<ConditionSystem>();
        var tbCrowd = TableManager.Instance.Tables.TbCrowd;

        cfg.Data.CrowdConfig best = null;
        foreach (var id in crowdIds)
        {
            var config = tbCrowd.GetOrDefault(id);
            if (config == null)
            {
                Debug.LogError($"[BuildingCrowd] {name} 配了不存在的crowd id: {id}");
                continue;
            }

            if (!conditionSystem.CheckAll(config.UnlockCondition, config.UnlockConditionParam,
                    $"Crowd {config.Id}({config.Name}) @ {name}")) continue;

            if (best == null || config.Id > best.Id) best = config;
        }
        return best;
    }

    private void PlayCrowd(cfg.Data.CrowdConfig config)
    {
        StopAll(); // 换crowd前先拆上一张图
        _graph = PlayableGraph.Create($"BuildingCrowd_{name}");
        _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

        int count = ResolveCount(config);
        PlayGroup(emojiAnchors, EmojiClipPaths, config.StatusEmoji, count, config, "emoji");
        PlayGroup(peopleAnchors, PeopleClipPaths, config.StatusPeople, count, config, "people");

        _graph.Play();
    }

    // 点亮前n个锚点各播同一段clip，用SetTime把起始时间在一个循环内均匀铺开做错落；多余锚点隐藏。
    // 泛型是因为emoji(CrowdStatus)和people(CrowdAction)是两套枚举，共用这一套播放逻辑。
    private void PlayGroup<TStatus>(List<Transform> anchors, Dictionary<TStatus, string> clipPaths,
        TStatus status, int count, cfg.Data.CrowdConfig config, string label)
    {
        if (anchors == null || anchors.Count == 0) return;

        AnimationClip clip = null;
        if (!clipPaths.TryGetValue(status, out var path) || string.IsNullOrEmpty(path))
            Debug.LogError($"[BuildingCrowd] 没为{label} {typeof(TStatus).Name}.{status}配clip路径（crowd id={config.Id} name={config.Name}）");
        else
        {
            clip = Resources.Load<AnimationClip>(path);
            if (clip == null)
                Debug.LogError($"[BuildingCrowd] {name} Resources.Load加载不到{label}动画clip: \"{path}\"" +
                               $"（{typeof(TStatus).Name}.{status}, crowd id={config.Id}，检查路径/clip是否在Resources下）");
        }

        int n = clip == null ? 0 : Mathf.Min(count, anchors.Count);
        for (int i = 0; i < anchors.Count; i++)
        {
            var anchor = anchors[i];
            if (anchor == null) continue;

            bool active = i < n;
            anchor.gameObject.SetActive(active);
            if (!active) continue;

            var animator = EnsureAnimator(anchor);
            if (animator == null) continue;

            var clipPlayable = AnimationClipPlayable.Create(_graph, clip);
            var output = AnimationPlayableOutput.Create(_graph, $"{label}{i}", animator);
            output.SetSourcePlayable(clipPlayable);
            clipPlayable.SetTime(clip.length * i / n); // 错落：第i个从循环内第i/n处起播
        }
    }

    // 将来：count来自表字段或PlayFab分档（投资越火→点亮越多）。现在先把预摆的锚点全部点亮。
    private int ResolveCount(cfg.Data.CrowdConfig config) => ShowAllAnchors;

    private void StopAll()
    {
        if (_graph.IsValid()) _graph.Destroy();
    }

    // 播clip绕不开Animator组件，但不需要Controller。锚点(或其子物体)没有就现补一个空的。
    private Animator EnsureAnimator(Transform anchor)
    {
        var animator = anchor.GetComponentInChildren<Animator>(true);
        if (animator == null) animator = anchor.gameObject.AddComponent<Animator>();
        return animator;
    }
}
