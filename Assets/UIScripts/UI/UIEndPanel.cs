using System.Collections;
using System.Collections.Generic;
using System.Linq;
using cfg.Enum;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	public class UIEndPanelData : UIPanelData
	{
	}
	public partial class UIEndPanel : UIPanel, IController
	{
		// 动态生成的岁数、年度内容和目标变更条目。
		// 它们根上就是一个TMP_Text，实例化后取其文本填内容。
		[SerializeField] private GameObject yearPrefab;
		[SerializeField] private GameObject yearlyRecordPrefab;
		[SerializeField] private GameObject goalChangePrefab;

		[SerializeField, Min(0.01f), Tooltip("字幕滚动速度（UI单位/秒），数值越大滚动越快")]
		private float scrollSpeed = 100f;
		[SerializeField] private float endFadeDuration = 1f; // 滚完后End淡入时长

		// 开场"goal"画面：先停留几秒再淡出，然后才开始滚字幕
		[SerializeField] private GameObject goalIntro;        // goal物体（整体淡出）
		[SerializeField] private TMP_Text goalIntroText;      // goal画面里的文字
		[SerializeField] private float goalHoldDuration = 4f; // goal停留时长
		[SerializeField] private float goalFadeDuration = 1f; // goal淡出时长

		private const string EndingBgm = "Sound/yume"; // 结局专用BGM（Resources相对路径，不带扩展名）

		private readonly List<GameObject> _spawnedRows = new List<GameObject>(); // 便于重开时清掉上次生成的
		private CanvasGroup _goalCg;
		private float _rollEndY;

		public IArchitecture GetArchitecture()
		{
			return Global.Interface;
		}
		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIEndPanelData ?? new UIEndPanelData();

			BackBtn.onClick.RemoveAllListeners();
			BackBtn.onClick.AddListener(() =>
			{
				StartCoroutine(OnExit());
			});
		}

		IEnumerator OnExit()
		{
			yield return UIKit.OpenPanelAsync<UIStartPanel>();
			this.CloseSelf();
		}

		protected override void OnOpen(IUIData uiData = null)
		{
		}

		// 物体激活后再构建+滚动：填PlayerName/Init，按年份插入岁数/改目标/年度内容，
		// 强制重排拿到内容高度，整卷从下往上滚，滚完reveal End。
		protected override void OnShow()
		{
			BgmPlayer.Play(EndingBgm); // 进结局画面即切到yume
			BuildCredits();            // 填内容、goal画面显示、End藏起
			PrepareRoll();             // 量高度、把整卷先藏到屏幕下方（goal开场期间不露字幕）
			PlayTimeline();            // goal停留→淡出→滚字幕→(滚完)End淡入
		}

		private void BuildCredits()
		{
			var player = this.GetModel<PlayerModel>();
			var tables = TableManager.Instance.Tables;

			if (End != null) End.gameObject.SetActive(false); // 结局画面先藏着，滚完才出

			// 开场goal画面：So we finished as...{当前要赢的Goal}
			if (goalIntro != null)
			{
				_goalCg = goalIntro.GetComponent<CanvasGroup>();
				if (_goalCg == null) _goalCg = goalIntro.AddComponent<CanvasGroup>();
				_goalCg.alpha = 1f;
				goalIntro.SetActive(true);
			}
			var currentGoal = tables.TbGoal.GetOrDefault(player.SelectedGoalId.Value);
			if (goalIntroText != null)
				goalIntroText.text = $"So we finished as...{(currentGoal != null ? currentGoal.Name : "")}";

			// 清掉上一次生成的条目（面板被复用时）
			foreach (var row in _spawnedRows)
			{
				if (row != null)
				{
					row.SetActive(false); // Destroy延迟到帧末，先退出布局，避免重复打开时量到旧内容。
					Destroy(row);
				}
			}
			_spawnedRows.Clear();

			// 片头：Casting 玩家名
			PlayerName.text = $"Casting {player.CharacterName.Value}";

			// Init：最初创角选的lifegoal（"你想过什么样的人生"）
			var lifeGoal = tables.TbLifeGoal.GetOrDefault(player.LifeGoalId.Value);
			Init.text = $"Init Goal\n{(lifeGoal != null ? lifeGoal.Name : "")}";

			// 按岁数分组：年份标题 → 当年所有目标变更 → 一份年度内容。
			int birthYear = LoadingSystem.PlayerBirthYear;
			int initialAge = GameDate.YearOf(LoadingSystem.DefaultStartDate) - birthYear;
			var summaries = new SortedDictionary<int, Dictionary<int, int>>();

			foreach (var yr in player.YearlyRecords)
			{
				AddYearSummary(summaries, yr.Age, yr.Days);
			}

			// 尚未定稿的当前年也参与分组；年末刚翻年且没有内容时，不额外显示空白下一年。
			if (player.CurrentYearSummary.Count > 0)
			{
				int currentAge = GameDate.YearOf(player.Today.Value) - birthYear;
				AddYearSummary(summaries, currentAge, player.CurrentYearSummary);
			}

			var goalsByAge = player.GoalChanges
				.OrderBy(gc => gc.DateKey)
				.ToLookup(gc => GameDate.YearOf(gc.DateKey) - birthYear);
			var ages = summaries.Keys.Concat(goalsByAge.Select(group => group.Key))
				.Append(initialAge).Distinct().OrderBy(age => age);

			foreach (int age in ages)
			{
				// Init Goal保留在所有年份之前，各年的条目依次插在Farewell前。
				SpawnRow(yearPrefab, age.ToString());
				foreach (var gc in goalsByAge[age])
				{
					SpawnRow(goalChangePrefab, BuildGoalText(gc.GoalId));
				}
				if (summaries.TryGetValue(age, out var days))
				{
					string text = BuildYearlyText(days);
					if (!string.IsNullOrEmpty(text)) SpawnRow(yearlyRecordPrefab, text);
				}
			}
		}

		private static void AddYearSummary(SortedDictionary<int, Dictionary<int, int>> summaries,
			int age, IReadOnlyDictionary<int, int> days)
		{
			if (!summaries.TryGetValue(age, out var summary))
			{
				summary = new Dictionary<int, int>();
				summaries.Add(age, summary);
			}
			foreach (var entry in days)
			{
				summary.TryGetValue(entry.Key, out int count);
				summary[entry.Key] = count + entry.Value;
			}
		}

		// 年度内容只显示各summaryCategory的天数，岁数由独立的EndingYear显示。
		private static string BuildYearlyText(IReadOnlyDictionary<int, int> days)
		{
			var parts = new List<string>();
			foreach (var key in days.Keys.OrderBy(k => k))
			{
				int d = days[key];
				if (d <= 0) continue;
				parts.Add($"{(ScheduleSummaryType)key} {d} days");
			}
			return string.Join(", ", parts);
		}

		// 改目标条目：和prefab占位文案同款 "Goal changed!\n<新目标名>"
		private static string BuildGoalText(int goalId)
		{
			var goal = TableManager.Instance.Tables.TbGoal.GetOrDefault(goalId);
			return $"Goal changed!\n{(goal != null ? goal.Name : $"Goal {goalId}")}";
		}

		// 生成一条并插到Farewell之前，保留Init Goal在所有动态条目之前。
		private void SpawnRow(GameObject prefab, string text)
		{
			if (prefab == null)
			{
				Debug.LogError("[UIEndPanel] 没指定credits条目prefab（yearPrefab/yearlyRecordPrefab/goalChangePrefab），请在Inspector里拖上");
				return;
			}

			var row = Instantiate(prefab, Endroll);
			row.transform.SetSiblingIndex(Farewell.transform.GetSiblingIndex());

			var tmp = row.GetComponentInChildren<TMP_Text>();
			if (tmp != null) tmp.text = text;

			_spawnedRows.Add(row);
		}

		// 量好内容高度，把整卷先藏到屏幕下方外（goal开场期间不能露出字幕）
		private void PrepareRoll()
		{
			Endroll.DOKill();
			LayoutRebuilder.ForceRebuildLayoutImmediate(Endroll); // 先排好，才量得到内容真实高度

			float viewport = ((RectTransform)transform).rect.height;
			float content = LayoutUtility.GetPreferredHeight(Endroll);
			float half = Endroll.rect.height * 0.5f; // Endroll pivot在中心，anchoredPosition指中心点

			_rollEndY = content + viewport; // 终点：一直升到整卷都移出屏幕上沿、看不见了
			// 起点：整卷压到屏幕下沿之下（含half，确保开场时底部一点都不露）
			Endroll.anchoredPosition = new Vector2(Endroll.anchoredPosition.x, -viewport - half);
		}

		// 时间线：goal停留 → goal淡出 → 开始滚字幕（StartRoll滚完自动reveal End）
		private void PlayTimeline()
		{
			if (goalIntro == null) { StartRoll(); return; } // 没配goal就直接滚

			var seq = DOTween.Sequence().SetLink(gameObject);
			seq.AppendInterval(goalHoldDuration);                              // 停留
			if (_goalCg != null) seq.Append(_goalCg.DOFade(0f, goalFadeDuration)); // 淡出
			seq.AppendCallback(() =>
			{
				goalIntro.SetActive(false);
				StartRoll();
			});
		}

		// 整卷从屏幕下方匀速升到全部移出上沿，滚完淡入End
		private void StartRoll()
		{
			float distance = Mathf.Abs(_rollEndY - Endroll.anchoredPosition.y);
			float scrollDuration = distance / Mathf.Max(0.01f, scrollSpeed);
			Endroll.DOAnchorPosY(_rollEndY, scrollDuration)
				.SetEase(Ease.Linear)
				.SetLink(gameObject)
				.OnComplete(RevealEnd);
		}

		private void RevealEnd()
		{
			if (End == null) return;

			// 淡入而不是硬切：End上没CanvasGroup就补一个，alpha 0→1
			var cg = End.GetComponent<CanvasGroup>();
			if (cg == null) cg = End.gameObject.AddComponent<CanvasGroup>();

			cg.alpha = 0f;
			End.gameObject.SetActive(true);
			cg.DOFade(1f, endFadeDuration).SetEase(Ease.InSine).SetLink(gameObject);
		}

		protected override void OnHide()
		{
		}

		protected override void OnClose()
		{
			Endroll.DOKill();
		}
	}
}
