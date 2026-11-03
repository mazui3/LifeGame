using System;
using System.Collections;
using System.Collections.Generic;
using cfg.Data;
using cfg.Enum;
using DG.Tweening;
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

		[Header("选项入场")]
		[Tooltip("每个选项从目标位置下方多少像素滑入")]
		[SerializeField] private float optionRiseOffset = 40f;
		[Tooltip("单个选项淡入+上移的时长(秒)")]
		[SerializeField] private float optionRevealDuration = 0.25f;
		[Tooltip("相邻选项入场错开的间隔(秒)")]
		[SerializeField] private float optionStagger = 0.08f;

		[Header("聊天滚动")]
		[Tooltip("新气泡出现时滚到底的动画时长(秒)，0=瞬间无动画")]
		[SerializeField] private float scrollToBottomDuration = 0.35f;

		[Header("气泡出现序列帧")]
		[Tooltip("逐帧切换Image.sprite的播放帧率")]
		[SerializeField] private float bubbleAnimFps = 12f;

		// 气泡序列帧在Resources下的目录，帧图命名 {prefix}_1 .. {prefix}_N
		private const string BubbleFrameDir = "Sprites/TextBubbleAnimation";
		private const string ThirdPersonFramePrefix = "TextBubble";   // 对方气泡序列帧前缀
		private const string FirstPersonFramePrefix = "TextBubble2";  // 我方气泡序列帧前缀
		// 帧图缓存：首次按前缀从Resources加载好后复用，避免每条消息都重新Load
		private readonly Dictionary<string, Sprite[]> _frameCache = new Dictionary<string, Sprite[]>();

		private BuildingInteractionConfig _config;
		private Story _story;

		// Messages 所在的 ScrollRect（Messages 是它的 Content）：新气泡出现时用来滚到底
		private ScrollRect _messagesScroll;
		private ScrollRect MessagesScroll =>
			_messagesScroll != null ? _messagesScroll
			: (_messagesScroll = Messages != null ? Messages.GetComponentInParent<ScrollRect>() : null);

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

			// 银行还贷：问过loan后隐形解锁"Pay the loan"选项；选中后一次性扣现金付清
			var money = this.GetSystem<MoneySystem>();
			story.BindExternalFunction("markLoanUnlocked", () => money.MarkLoanUnlocked());
			story.BindExternalFunction("payLoan", () => { money.PayOffLoan(); });
			story.BindExternalFunction("unlockInvestment", () => money.UnlockInvestmentAccount());

			// 医院看病：返回1=付得起药(扣80回100血减100疲劳)，0=钱不够(医院特殊帮助回50减50)
			var health = this.GetSystem<HealthSystem>();
			story.BindExternalFunction("treatSickness", () => health.TreatSickness() ? 1 : 0);

			// 彩票：buyLottery返回1=买到(扣20)/0=钱不够；checkLottery返回中奖金额(0=未中奖)
			var lottery = this.GetSystem<LotterySystem>();
			story.BindExternalFunction("buyLottery", () => lottery.BuyTicket() ? 1 : 0);
			story.BindExternalFunction("checkLottery", () => lottery.CheckTicket());

			// 出行：library问过夜校(library_study)后解锁"可去市中心"，供GameCondition.CanVisitDowntown判定
			var travel = this.GetSystem<TravelSystem>();
			story.BindExternalFunction("unlockDowntown", () => travel.UnlockDowntown());

			// 大学：university报名夜校后置SchoolModel.UnlockNightSchool，
			// NightSchool日程(preCondition=GameCondition.UnlockNightSchool=20)随即通过解锁判定
			var school = this.GetSystem<SchoolSystem>();
			story.BindExternalFunction("unlockNightSchool", () => school.UnlockNightSchool());

			// 办公楼(building)：发邮件辞职，摘掉Employed，非全日制学生转Neet，
			// 之后EnsureDefaultSchedules按Neet预设日程每月自动排满全职炒股(schedule19)
			var work = this.GetSystem<WorkSystem>();
			story.BindExternalFunction("quitJob", () => work.QuitJob());
			// 办公楼(building)：向老板求复职，摘掉Neet重新Employed(辞职的逆操作)
			story.BindExternalFunction("rejoinJob", () => work.ReturnToJob());
		}

		// 把游戏里的实时数值推进 ink 变量，供 {schoolDebt} 这类内联显示/条件使用。
		// ink 脚本需先 VAR schoolDebt = 0；没声明就跳过(不报错)。
		private void PushInkVariables()
		{
			if (_story == null) return;
			if (_story.variablesState.GlobalVariableExistsWithName("schoolDebt"))
				_story.variablesState["schoolDebt"] =
					this.GetSystem<SystemDataSystem>().GetVariableValue(BuiltInVariable.TuitionDebt);

			// cash / loanUnlocked 供银行"还贷"分支做"钱够不够""选项是否出现"判定
			if (_story.variablesState.GlobalVariableExistsWithName("cash"))
				_story.variablesState["cash"] = this.GetModel<MoneyModel>().CashAmount.Value;
			if (_story.variablesState.GlobalVariableExistsWithName("loanUnlocked"))
				_story.variablesState["loanUnlocked"] = this.GetSystem<MoneySystem>().IsLoanUnlocked;

			// canBuyLottery / canCheckLottery 供grocery的彩票选项显示判定
			var lottery = this.GetSystem<LotterySystem>();
			if (_story.variablesState.GlobalVariableExistsWithName("canBuyLottery"))
				_story.variablesState["canBuyLottery"] = lottery.CanBuy;
			if (_story.variablesState.GlobalVariableExistsWithName("canCheckLottery"))
				_story.variablesState["canCheckLottery"] = lottery.CanCheck;

			// isEmployed 供building的"休息日不想来 / 没什么好怀念"分支判定
			if (_story.variablesState.GlobalVariableExistsWithName("isEmployed"))
				_story.variablesState["isEmployed"] =
					this.GetModel<PlayerModel>().HasStatus(PlayerStatus.Employed);

			// isNeet 供building"向老板求复职"选项的显示判定(辞职后才出现)
			if (_story.variablesState.GlobalVariableExistsWithName("isNeet"))
				_story.variablesState["isNeet"] =
					this.GetModel<PlayerModel>().HasStatus(PlayerStatus.Neet);

			// nightSchoolUnlocked 供university隐藏已报名后的"Apply for night school"选项(跨次进门也生效)
			if (_story.variablesState.GlobalVariableExistsWithName("nightSchoolUnlocked"))
				_story.variablesState["nightSchoolUnlocked"] =
					this.GetModel<SchoolModel>().UnlockNightSchool;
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

		// 对方消息：先空着气泡播放出现动画(序列帧，含变大/三个点)，动画结束再填入真文字
		private IEnumerator RevealThirdPerson(string text)
		{
			var go = SpawnMessage(thirdPersonMsgPrefab, Messages, "");
			if (go == null) yield break;

			var label = go.GetComponentInChildren<TMP_Text>(true);
			yield return PlayBubbleIntro(go, label, text, ThirdPersonFramePrefix);
		}

		// 我方消息：同样先播出现动画，动画结束再显示文字
		private IEnumerator RevealFirstPerson(string text)
		{
			var go = SpawnMessage(firstPersonMsgPrefab, Messages, "");
			if (go == null) yield break;

			var label = go.GetComponentInChildren<TMP_Text>(true);
			yield return PlayBubbleIntro(go, label, text, FirstPersonFramePrefix);
		}

		// 气泡出现：逐帧切换Image.sprite播放序列帧(含变大/三个点)，播完再把文字填进去。
		// 用代码逐帧而非Animation/Animator组件：legacy Animation放不了sprite(PPtr)曲线，
		// 代码播最省事也最可控。加载不到帧图就直接显示文字兜底，不卡住队列。
		private IEnumerator PlayBubbleIntro(GameObject go, TMP_Text label, string text, string framePrefix)
		{
			// 空气泡刚出现就先滚到底，让“正在出现”的动画停留在视野最下方
			ScrollMessagesToBottom();

			var image = go.GetComponent<Image>();
			var frames = GetFrames(framePrefix);
			if (image != null && frames.Length > 0)
			{
				float frameTime = bubbleAnimFps > 0f ? 1f / bubbleAnimFps : 0f;
				foreach (var frame in frames)
				{
					image.sprite = frame;
					if (frameTime > 0f) yield return new WaitForSeconds(frameTime);
				}
			}

			// 出现动画播完、文字真正显示的这一刻再响效果音，并随文字撑高重新滚到底
			if (label != null) label.text = text;
			SfxPlayer.Play("Sound/SFX/message");
			ScrollMessagesToBottom();
		}

		// 把聊天滚到底：新气泡会改变 Content 高度，必须先强制重建 Layout，
		// 否则 verticalNormalizedPosition 还是按旧高度算、滚不到真正底部（和短信软件一样停在最新消息）。
		// 重建后内容被撑高、当前位置会相对偏上，再用 DOTween 从该位置平滑滚到底(0)，
		// 视觉上就是旧消息往上顺滑移动、把新气泡让到视线下方，而不是硬切。
		private void ScrollMessagesToBottom()
		{
			var scroll = MessagesScroll;
			if (scroll == null) return;

			Canvas.ForceUpdateCanvases();
			LayoutRebuilder.ForceRebuildLayoutImmediate(Messages);
			Canvas.ForceUpdateCanvases();

			// 同一时刻只保留一个滚动动画，连续两次调用(气泡出现/文字填入)时后者接管
			scroll.DOKill();

			if (scrollToBottomDuration <= 0f)
			{
				scroll.verticalNormalizedPosition = 0f;
				return;
			}

			// SetLink：面板销毁时自动杀掉动画，避免 tween 还在操作已销毁的 ScrollRect
			scroll.DOVerticalNormalizedPos(0f, scrollToBottomDuration)
				.SetEase(Ease.OutCubic)
				.SetLink(gameObject);
		}

		// 按前缀从Resources加载序列帧(命名 {prefix}_1.._N，到第一个缺号为止)，加载好后缓存复用
		private Sprite[] GetFrames(string prefix)
		{
			if (_frameCache.TryGetValue(prefix, out var cached)) return cached;

			var list = new List<Sprite>();
			for (int i = 1; ; i++)
			{
				var sprite = Resources.Load<Sprite>($"{BubbleFrameDir}/{prefix}_{i}");
				if (sprite == null) break;
				list.Add(sprite);
			}
			if (list.Count == 0)
				Debug.LogWarning($"[UIBuildingPanel] 气泡序列帧加载不到: Resources/{BubbleFrameDir}/{prefix}_1 ...");

			var frames = list.ToArray();
			_frameCache[prefix] = frames;
			return frames;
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

		// 停止当前播放并清空待播队列（面板复用/关闭时）
		private void StopPlayer()
		{
			if (_player != null) { StopCoroutine(_player); _player = null; }
			_steps.Clear();
			_pendingChoices.Clear();
			// 复用面板时停掉可能还在跑的滚动动画，免得它继续把位置拉到底、盖掉下次的复位
			if (MessagesScroll != null) MessagesScroll.DOKill();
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
