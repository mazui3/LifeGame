using System;
using System.Collections;
using System.Collections.Generic;
using cfg.Data;
using cfg.Enum;
using Ink.Runtime;
using Ink.UnityIntegration;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// 进入某个建筑时打开：BuildingId = TbBuildingInteraction 主键，决定这次显示哪个建筑的问候和选项
	public class UIBuildingPanelData : UIPanelData
	{
		public int BuildingId;
	}

	// 仿手机短信，由 Ink 剧情驱动：进门按 _config.Name 跳到对应 knot，
	// Ink 的每行台词作为对方(ThirdPerson)气泡逐条弹出，到达选择点时把
	// currentChoices 作为可选项(气泡变蓝)列出；玩家点选+Send后，生成一条
	// FirstPersonMsg(选项文本)，再让 Ink 走该分支把对方回复继续入队。
	// 分支/回环/条件选项全部写在 Assets/Ink/BuildingDialogues.ink 里。
	public partial class UIBuildingPanel : UIPanel, IController
	{
		public IArchitecture GetArchitecture() => Global.Interface;

		// 三种气泡预制体在Inspector里拖进来（Designer不生成，和ScheduleItem.dragIconPrefab同套路）
		[SerializeField] private GameObject thirdPersonMsgPrefab; // 对方气泡
		[SerializeField] private GameObject firstPersonMsgPrefab; // 玩家气泡
		[SerializeField] private GameObject optionMsgPrefab;      // 可选项气泡

		[Header("Ink 剧情")]
		[Tooltip("BuildingDialogues.ink 导入生成的 InkFile 资源，直接把 .ink 文件拖进来")]
		[SerializeField] private InkFile inkStory;

		// 选中的选项气泡高亮成蓝色，取消选中恢复原色
		private static readonly Color SelectedColor = new Color(0f, 0.48f, 1f);

		[Header("打字动画")]
		[Tooltip("对方气泡出现前的\"正在输入…\"停留时长(秒)")]
		[SerializeField] private float typingDuration = 0.8f;
		[Tooltip("三个点循环切换的间隔(秒)")]
		[SerializeField] private float dotInterval = 0.3f;
		[Tooltip("气泡放大出现的时长(秒)")]
		[SerializeField] private float revealDuration = 0.25f;
		[Tooltip("气泡出现前的起始缩放(0~1)，从这里弹到原大小")]
		[SerializeField] private float startScale = 0.6f;

		[Header("选项入场")]
		[Tooltip("每个选项从目标位置下方多少像素滑入")]
		[SerializeField] private float optionRiseOffset = 40f;
		[Tooltip("单个选项淡入+上移的时长(秒)")]
		[SerializeField] private float optionRevealDuration = 0.25f;
		[Tooltip("相邻选项入场错开的间隔(秒)")]
		[SerializeField] private float optionStagger = 0.08f;

		[Header("气泡底图 small→big(可选，两张都配才切换)")]
		[Tooltip("ThirdPerson打字/起始阶段的小气泡")]
		[SerializeField] private Sprite thirdPersonBubbleSmall;
		[Tooltip("ThirdPerson放大后的大气泡")]
		[SerializeField] private Sprite thirdPersonBubbleBig;
		[Tooltip("FirstPerson起始阶段的小气泡")]
		[SerializeField] private Sprite firstPersonBubbleSmall;
		[Tooltip("FirstPerson放大后的大气泡")]
		[SerializeField] private Sprite firstPersonBubbleBig;

		private BuildingInteractionConfig _config;
		private Story _story;

		// 消息串行播放队列：进门问候、选项入场、发送后的我方消息+对方回复都排队逐条播，避免同帧叠在一起
		private enum StepKind { ThirdPerson, FirstPerson, ShowOptions }
		private struct QueuedStep { public StepKind Kind; public string Text; }
		private readonly Queue<QueuedStep> _steps = new Queue<QueuedStep>();
		private Coroutine _player;
		private bool Playing => _player != null; // 播放中锁住选择/发送

		// 待入场的选项：Setup时先收集，等问候动画播完再从下往上淡入生成
		private readonly List<Choice> _pendingChoices = new List<Choice>();

		// 每个已生成的选项：对应的 Ink 选择 + 它的气泡Image(用于换色) + 原始颜色(取消选中时还原)
		private class OptionView
		{
			public Choice Choice;
			public Image Bubble;
			public Color NormalColor;
		}
		private readonly List<OptionView> _options = new List<OptionView>();
		private OptionView _selected;

		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIBuildingPanelData ?? new UIBuildingPanelData();

			// 按钮只连一次；每次开面板的数据刷新放在OnOpen
			BackBtn.onClick.RemoveAllListeners();
			BackBtn.onClick.AddListener( () =>
			{
				SfxPlayer.Play("Sound/SFX/openDoor");
				CloseWithIris();
			});

			SendButton.onClick.RemoveAllListeners();
			SendButton.onClick.AddListener(OnSend);
		}

		protected override void OnOpen(IUIData uiData = null)
		{
			// 面板可能被不同建筑复用，每次打开都可能带新的BuildingId
			if (uiData is UIBuildingPanelData data) mData = data;
			Setup(mData.BuildingId);
		}

		private void Setup(int buildingId)
		{
			_config = TableManager.Instance.Tables.TbBuildingInteraction.GetOrDefault(buildingId);
			if (_config == null)
			{
				Debug.LogError($"[UIBuildingPanel] TbBuildingInteraction 里没有建筑 {buildingId}");
				return;
			}

			// 背景图（配了才换，加载不到只警告不报错）
			if (!string.IsNullOrEmpty(_config.Background))
			{
				var bg = Resources.Load<Sprite>(_config.Background);
				if (bg != null) Background.sprite = bg;
				else Debug.LogWarning($"[UIBuildingPanel] 建筑 {buildingId} 背景图加载不到: {_config.Background}");
			}

			// 复用面板时先停掉上一次的播放、清掉对话和选项
			StopPlayer();
			ClearChildren(Messages);
			ClearOptions();
			// 上次选项入场动画若被中断，Layout可能停在关闭态，复位
			var optLayout = Options.GetComponent<LayoutGroup>();
			if (optLayout != null) optLayout.enabled = true;

			// 建立 Ink 剧情：每个建筑 = 一个 knot，knot 名 == _config.Name
			if (inkStory == null)
			{
				Debug.LogError("[UIBuildingPanel] 没在Inspector里拖入 Ink 剧情(inkStory)");
				return;
			}
			_story = new Story(inkStory.storyJson);
			BindInkFunctions(_story);

			try
			{
				_story.ChoosePathString(_config.Name);
			}
			catch (Exception e)
			{
				Debug.LogError($"[UIBuildingPanel] Ink 剧情里找不到建筑 knot \"{_config.Name}\": {e.Message}");
				return;
			}

			// 推进剧情：对方台词逐条入队 -> 到达选择点时选项入场
			Advance();

			RefreshSendInteractable();
		}

		// 绑定 Ink 外部函数：让 ink 脚本能查游戏状态来做条件选项
		// (例：+ { keywordCount("investment") >= 3 } [...] )
		private void BindInkFunctions(Story story)
		{
			var search = this.GetSystem<SearchStatsSystem>();
			story.BindExternalFunction("keywordCount", (string key) => search.GetKeywordCount(key));
			story.BindExternalFunction("categoryCount", (string cat) => search.GetCategoryCount(cat));
			story.BindExternalFunction("majorId", () => this.GetModel<PlayerModel>().MajorId.Value);
		}

		// 把游戏里的实时数值推进 ink 变量，供 {schoolDebt} 这类内联显示/条件使用。
		// ink 脚本需先 VAR schoolDebt = 0；没声明就跳过(不报错)。
		private void PushInkVariables()
		{
			if (_story == null) return;
			if (_story.variablesState.GlobalVariableExistsWithName("schoolDebt"))
				_story.variablesState["schoolDebt"] =
					this.GetSystem<SystemDataSystem>().GetVariableValue(BuiltInVariable.TuitionDebt);
		}

		// 推进 Ink：canContinue 的每行作为对方气泡逐条入队；到达选择点就把
		// currentChoices 收进待入场列表并触发选项入场。没内容也没选项 = 本段结束。
		private void Advance()
		{
			if (_story == null) return;

			PushInkVariables();

			while (_story.canContinue)
			{
				string line = _story.Continue().Trim();
				if (!string.IsNullOrEmpty(line)) Enqueue(thirdPerson: true, line);
			}

			if (_story.currentChoices.Count > 0)
			{
				_pendingChoices.Clear();
				_pendingChoices.AddRange(_story.currentChoices);
				Enqueue(StepKind.ShowOptions);
			}
		}

		// 生成一条消息气泡，文本写进气泡里的TMP子物体
		private GameObject SpawnMessage(GameObject prefab, RectTransform parent, string text)
		{
			if (prefab == null)
			{
				Debug.LogError("[UIBuildingPanel] 消息气泡预制体没在Inspector里赋值");
				return null;
			}

			var go = Instantiate(prefab, parent);
			go.SetActive(true);
			go.transform.SetAsLastSibling(); // 新消息排到最下面

			var label = go.GetComponentInChildren<TMP_Text>(true);
			if (label != null) label.text = text;
			else Debug.LogError("[UIBuildingPanel] 消息气泡预制体里找不到TMP_Text");
			return go;
		}

		// 生成一个可选项气泡：默认预制体没有Button，运行时补一个用来接收点击
		private GameObject SpawnOption(Choice choice)
		{
			var go = SpawnMessage(optionMsgPrefab, Options, choice.text);
			if (go == null) return null;

			var bubble = go.GetComponent<Image>();
			var view = new OptionView
			{
				Choice = choice,
				Bubble = bubble,
				NormalColor = bubble != null ? bubble.color : Color.white,
			};

			var button = go.GetComponent<Button>();
			if (button == null) button = go.AddComponent<Button>();
			if (bubble != null) button.targetGraphic = bubble;
			button.onClick.AddListener(() => Select(view));

			_options.Add(view);
			return go;
		}

		// 单选：点新的就把旧的高亮取消
		private void Select(OptionView view)
		{
			if (Playing) return; // 播放中不让改选择
			if (_selected == view) return;

			if (_selected != null && _selected.Bubble != null)
				_selected.Bubble.color = _selected.NormalColor;

			_selected = view;
			if (view.Bubble != null) view.Bubble.color = SelectedColor;

			RefreshSendInteractable();
		}

		private void OnSend()
		{
			if (Playing || _selected == null || _story == null) return;

			var choice = _selected.Choice;

			// 本轮选项先全部删除，再排队播：我方消息(选项文本)直接弹出 ->
			// 让 Ink 走这个分支，把对方回复 + 下一轮选项继续入队
			ClearOptions();
			Enqueue(thirdPerson: false, choice.text);
			_story.ChooseChoiceIndex(choice.index);
			Advance();
		}

		// 清空Options容器下所有选项气泡并复位选中态
		private void ClearOptions()
		{
			ClearChildren(Options);
			_options.Clear();
			_selected = null;
		}

		private void RefreshSendInteractable()
		{
			SendButton.interactable = !Playing && _selected != null;
		}

		// ---- 消息串行播放 + 打字动画 ----

		// 入队一步；没在播就起协程开始播
		private void Enqueue(bool thirdPerson, string text)
			=> Enqueue(thirdPerson ? StepKind.ThirdPerson : StepKind.FirstPerson, text);

		private void Enqueue(StepKind kind, string text = null)
		{
			_steps.Enqueue(new QueuedStep { Kind = kind, Text = text });
			if (_player == null) _player = StartCoroutine(PlayLoop());
			RefreshSendInteractable();
		}

		private IEnumerator PlayLoop()
		{
			while (_steps.Count > 0)
			{
				var step = _steps.Dequeue();
				switch (step.Kind)
				{
					case StepKind.ThirdPerson: yield return RevealThirdPerson(step.Text); break;
					case StepKind.FirstPerson: yield return RevealFirstPerson(step.Text); break;
					case StepKind.ShowOptions: yield return RevealOptions(); break;
				}
			}
			_player = null;
			RefreshSendInteractable();
		}

		// 对方消息：先小气泡循环三个点("正在输入…")，停一会儿再出真文字并弹大
		private IEnumerator RevealThirdPerson(string text)
		{
			var go = SpawnMessage(thirdPersonMsgPrefab, Messages, "");
			if (go == null) yield break;

			var label = go.GetComponentInChildren<TMP_Text>(true);
			var bubble = go.GetComponent<Image>();
			bool swap = bubble != null && thirdPersonBubbleSmall != null && thirdPersonBubbleBig != null;
			if (swap) bubble.sprite = thirdPersonBubbleSmall; // 打字阶段用小气泡

			go.transform.localScale = Vector3.one * startScale;

			float elapsed = 0f;
			int dots = 0;
			while (elapsed < typingDuration)
			{
				dots = dots % 3 + 1;
				if (label != null) label.text = new string('.', dots);
				float step = Mathf.Min(dotInterval, typingDuration - elapsed);
				yield return new WaitForSeconds(step);
				elapsed += step;
			}

			if (label != null) label.text = text;
			// 放大到1/4处换成大气泡
			yield return ScaleTo(go.transform, Vector3.one * startScale, Vector3.one, revealDuration,
				swap ? bubble : null, thirdPersonBubbleBig, 0.25f);
		}

		// 我方消息：不打字，直接弹出（从略小弹到原大小）
		private IEnumerator RevealFirstPerson(string text)
		{
			var go = SpawnMessage(firstPersonMsgPrefab, Messages, text);
			if (go == null) yield break;

			var bubble = go.GetComponent<Image>();
			bool swap = bubble != null && firstPersonBubbleSmall != null && firstPersonBubbleBig != null;
			if (swap) bubble.sprite = firstPersonBubbleSmall;

			yield return ScaleTo(go.transform, Vector3.one * 0.8f, Vector3.one, revealDuration,
				swap ? bubble : null, firstPersonBubbleBig, 0.25f);
		}

		// 选项入场：一次性生成全部(先透明)，让Layout摆好位置后关掉它，
		// 再逐个从目标位置下方滑入+淡入，相邻错开optionStagger，形成从下往上依次冒出。
		// 关Layout是因为它每帧会把anchoredPosition重排回去、盖掉我们的位移动画
		private IEnumerator RevealOptions()
		{
			if (_pendingChoices.Count == 0) yield break;

			var rects = new List<RectTransform>();
			var groups = new List<CanvasGroup>();
			foreach (var choice in _pendingChoices)
			{
				var go = SpawnOption(choice);
				if (go == null) continue;

				var cg = go.GetComponent<CanvasGroup>();
				if (cg == null) cg = go.AddComponent<CanvasGroup>();
				cg.alpha = 0f;
				rects.Add(go.GetComponent<RectTransform>());
				groups.Add(cg);
			}
			_pendingChoices.Clear();
			if (rects.Count == 0) yield break;

			// 先让Layout把选项摆到最终位置并记录，再关掉Layout自己动画
			LayoutRebuilder.ForceRebuildLayoutImmediate(Options);
			var targets = new Vector2[rects.Count];
			for (int i = 0; i < rects.Count; i++) targets[i] = rects[i].anchoredPosition;

			var layout = Options.GetComponent<LayoutGroup>();
			if (layout != null) layout.enabled = false;

			float total = optionRevealDuration + optionStagger * (rects.Count - 1);
			float t = 0f;
			while (t < total)
			{
				t += Time.deltaTime;
				for (int i = 0; i < rects.Count; i++)
				{
					float k = Mathf.Clamp01((t - i * optionStagger) / optionRevealDuration);
					float e = 1f - Mathf.Pow(1f - k, 3f); // OutCubic
					// e从0→1：位置从target下方optionRiseOffset滑到target，alpha同步淡入
					rects[i].anchoredPosition = targets[i] + Vector2.up * (optionRiseOffset * (e - 1f));
					groups[i].alpha = k;
				}
				yield return null;
			}

			for (int i = 0; i < rects.Count; i++)
			{
				rects[i].anchoredPosition = targets[i];
				groups[i].alpha = 1f;
			}
			if (layout != null) layout.enabled = true;
		}

		// 纯协程做缩放，OutBack缓动带"弹一下"。用协程不用DOTween，面板销毁时随协程一起停，无悬空tween。
		// 可选：放大进度到swapAt(0~1)时把bubble.sprite换成swapSprite(小气泡→大气泡)
		private static IEnumerator ScaleTo(Transform tr, Vector3 from, Vector3 to, float duration,
			Image bubble = null, Sprite swapSprite = null, float swapAt = 0f)
		{
			bool canSwap = bubble != null && swapSprite != null;
			if (duration <= 0f)
			{
				tr.localScale = to;
				if (canSwap) bubble.sprite = swapSprite;
				yield break;
			}

			bool swapped = false;
			float t = 0f;
			tr.localScale = from;
			while (t < duration)
			{
				t += Time.deltaTime;
				float p = Mathf.Clamp01(t / duration);
				tr.localScale = Vector3.LerpUnclamped(from, to, EaseOutBack(p));
				if (canSwap && !swapped && p >= swapAt) { bubble.sprite = swapSprite; swapped = true; }
				yield return null;
			}
			tr.localScale = to;
			if (canSwap && !swapped) bubble.sprite = swapSprite; // 兜底：swapAt≈1时确保换上
		}

		private static float EaseOutBack(float x)
		{
			const float c1 = 1.70158f, c3 = c1 + 1f;
			float x1 = x - 1f;
			return 1f + c3 * x1 * x1 * x1 + c1 * x1 * x1;
		}

		// 停止当前播放并清空待播队列（面板复用/关闭时）
		private void StopPlayer()
		{
			if (_player != null) { StopCoroutine(_player); _player = null; }
			_steps.Clear();
			_pendingChoices.Clear();
		}

		// 关面板也走圆形过场(和进建筑对称)：收拢到全黑时才CloseSelf、再扩开露出地图。
		// 面板没有世界锚点，圆心取屏幕中心。协程跑在常驻的ScreenTransitionView上，不受本面板销毁影响
		private void CloseWithIris()
		{
			this.GetSystem<ScreenTransitionSystem>().PlayIrisTransition(
				getFocusScreenPos: () => new Vector2(Screen.width * 0.5f, Screen.height * 0.5f),
				onBlackout: CloseSelf);
		}

		// 注：选项的解锁/条件判定已移到 Ink 脚本里(条件选项 + keywordCount/categoryCount/majorId
		// 外部函数)，原来的 DataUnlockCondition 评估逻辑不再需要。

		private static void ClearChildren(Transform parent)
		{
			for (int i = parent.childCount - 1; i >= 0; i--)
				Destroy(parent.GetChild(i).gameObject);
		}

		protected override void OnShow()
		{
		}

		protected override void OnHide()
		{
		}

		protected override void OnClose()
		{
			StopPlayer();
		}
	}
}
