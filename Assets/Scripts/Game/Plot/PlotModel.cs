using System.Collections.Generic;
using QFramework;

// 剧情的玩家侧状态：哪些剧情已经播过了。
// onceOnly的剧情靠它避免重进游戏又播一遍开场白
public class PlotModel : DataModels
{
    public const string PlayedSaveKey = "PlotModel_played";

    private List<int> _playedPlotIds = new List<int>();

    public bool HasPlayed(int plotId) => _playedPlotIds.Contains(plotId);

    public void MarkPlayed(int plotId)
    {
        if (_playedPlotIds.Contains(plotId)) return;

        _playedPlotIds.Add(plotId);
        Save(); // 剧情播完就存，避免中途退出后重播
    }

    protected override void OnDataModelInit()
    {
        if (ES3.KeyExists(PlayedSaveKey))
            _playedPlotIds = ES3.Load<List<int>>(PlayedSaveKey);
    }

    public override void Save()
    {
        ES3.Save(PlayedSaveKey, _playedPlotIds);
    }
}
