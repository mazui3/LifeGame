using System;
using System.Collections.Generic;
using cfg.Data;
using QFramework;
using UnityEngine;

// 对话：按id取配置、开面板、期间把镜头拉近到"玩家+说话者"，播完复原。
// 结构与PlotSystem同构，只是多了镜头这一环。
// 支持一次连播多段(NPC的多段对话)：镜头在整串首尾只拉近/复原一次，段与段之间不松。
public class DialogSystem : AbstractSystem
{
    public bool IsTalking { get; private set; }

    protected override void OnInit() { }

    // 单段对话。speakerAnchor：气泡贴哪儿（说话者的"脑门"）。播完（或没有内容）都会回调onFinished
    public void PlayDialog(int dialogId, Transform speakerAnchor, Action onFinished = null)
        => PlayDialogs(new List<int> { dialogId }, speakerAnchor, onFinished);

    // 连播多段：按顺序一段接一段播，整串期间镜头保持拉近、IsTalking保持true，全部播完才复原+回调。
    // 触发条件(TbDialog.TriggerCondition)不满足的段会被过滤掉；全被过滤/没内容则直接回调onFinished。
    public void PlayDialogs(IReadOnlyList<int> dialogIds, Transform speakerAnchor, Action onFinished = null)
    {
        var configs = new List<DialogConfig>();
        if (dialogIds != null)
        {
            foreach (var id in dialogIds)
            {
                var cfg = TableManager.Instance.Tables.TbDialog.GetOrDefault(id);
                if (cfg == null)
                {
                    Debug.LogError($"[DialogSystem] TbDialog里找不到对话: {id}");
                    continue;
                }

                // 触发条件不满足就当没这段对话（NPC的出现前提在NPCDialog.appearCondition里判过了，
                // 被引用的TbDialog一般应TriggerCondition=None，别在这里二次把门禁住）
                if (!this.GetSystem<ConditionSystem>().CheckAll(cfg.TriggerCondition, cfg.TriggerParam,
                        $"Dialog {cfg.Id}({cfg.Name}) trigger")) continue;

                configs.Add(cfg);
            }
        }

        if (configs.Count == 0)
        {
            onFinished?.Invoke();
            return;
        }

        var player = this.GetSystem<MapSystem>().Player;
        IsTalking = true;

        // 镜头拉近，把玩家和说话者一起框住（整串只做一次）
        var dialogCameraSystem = this.GetSystem<DialogCameraSystem>();
        dialogCameraSystem.FocusOn(speakerAnchor);

        PlayConfigAt(configs, 0, speakerAnchor,
            player != null ? player.transform : null, dialogCameraSystem, onFinished);
    }

    // 递归式逐段播：播完第index段在其OnFinished里接上第index+1段，期间不动镜头；越界=整串结束
    private void PlayConfigAt(List<DialogConfig> configs, int index, Transform speakerAnchor,
        Transform playerTransform, DialogCameraSystem dialogCameraSystem, Action onFinished)
    {
        if (index >= configs.Count)
        {
            IsTalking = false;
            dialogCameraSystem.Release();
            onFinished?.Invoke();
            return;
        }

        UIKit.OpenPanelAsync<QFramework.Example.UIDialogPanel>(UILevel.Common,
                new QFramework.Example.UIDialogPanelData
                {
                    Config = configs[index],
                    SpeakerAnchor = speakerAnchor,
                    PlayerTransform = playerTransform,
                    // 用对话相机的最终朝向判尾巴左右，绕开主相机blend期间的抖动
                    DialogCameraTransform = dialogCameraSystem.ActiveCameraTransform,
                    OnFinished = () => PlayConfigAt(configs, index + 1, speakerAnchor,
                        playerTransform, dialogCameraSystem, onFinished)
                })
            .ToAction().StartCurrentScene();
    }
}

public class PlayDialogCommand : AbstractCommand
{
    private readonly int _dialogId;
    private readonly Transform _speakerAnchor;

    public PlayDialogCommand(int dialogId, Transform speakerAnchor)
    {
        _dialogId = dialogId;
        _speakerAnchor = speakerAnchor;
    }

    protected override void OnExecute()
    {
        this.GetSystem<DialogSystem>().PlayDialog(_dialogId, _speakerAnchor);
    }
}
