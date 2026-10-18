using System;
using cfg.Data;
using cfg.Enum;
using QFramework;
using UnityEngine;

// 剧情：按触发点挑出该播的那一段，交给UIPlotPanel演，播完记账。
// 触发点本身不判断"该不该播"，只管在合适的时机问一句
public class PlotSystem : AbstractSystem
{
    protected override void OnInit() { }

    // 在这个触发点上有没有该播的剧情？没有就返回null
    public PlotConfig FindPlotToPlay(PlotTrigger trigger)
    {
        var conditionSystem = this.GetSystem<ConditionSystem>();
        var plotModel = this.GetModel<PlotModel>();

        foreach (var cfg in TableManager.Instance.Tables.TbPlot.DataList)
        {
            if (cfg.TriggerType != trigger) continue;
            if (cfg.OnceOnly && plotModel.HasPlayed(cfg.Id)) continue;

            if (!conditionSystem.CheckAll(cfg.TriggerCondition, cfg.TriggerParam,
                    $"Plot {cfg.Id}({cfg.Name}) trigger")) continue;

            return cfg;
        }
        return null;
    }

    // 有剧情就播，播完（或本来就没有）都会回调onFinished，
    // 所以调用方可以放心把"接下来要做的事"挂在回调里
    public void PlayPlot(PlotTrigger trigger, Action onFinished = null)
    {
        var cfg = FindPlotToPlay(trigger);
        if (cfg == null)
        {
            onFinished?.Invoke();
            return;
        }

        // 开局和回归这两段剧情收尾时闪白，语气上更像"睁开眼睛开始新的一天"；
        // 其余剧情（月结算后）仍然用黑幕
        var exitColor = trigger == PlotTrigger.OnCreationDone || trigger == PlotTrigger.BackToGame
            ? Color.white
            : Color.black;

        // 剧情面板要盖在普通UI之上，所以开在PopUI层
        UIKit.OpenPanelAsync<QFramework.Example.UIPlotPanel>(UILevel.PopUI,
                new QFramework.Example.UIPlotPanelData
                {
                    Config = cfg,
                    // 剧情播完统一收尾：幕布落下 -> 全遮时才关面板并执行后续 -> 再淡出。
                    // 面板不自己关，否则会先露出底下的地图再黑屏，闪一下
                    OnFinished = () => this.GetSystem<ScreenTransitionSystem>().FadeThrough(
                        onBlackout: () =>
                        {
                            UIKit.ClosePanel<QFramework.Example.UIPlotPanel>();
                            this.GetModel<PlotModel>().MarkPlayed(cfg.Id);
                            onFinished?.Invoke();
                        },
                        color: exitColor)
                })
            .ToAction().StartCurrentScene();
    }
}

// 在某个触发点播剧情。没有该播的就什么也不发生
public class PlayPlotCommand : AbstractCommand
{
    private readonly PlotTrigger _trigger;
    private readonly Action _onFinished;

    public PlayPlotCommand(PlotTrigger trigger, Action onFinished = null)
    {
        _trigger = trigger;
        _onFinished = onFinished;
    }

    protected override void OnExecute()
    {
        this.GetSystem<PlotSystem>().PlayPlot(_trigger, _onFinished);
    }
}
