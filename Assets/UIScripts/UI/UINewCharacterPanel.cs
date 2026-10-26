using System.Collections.Generic;
using cfg.Enum;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using QFramework;

namespace QFramework.Example
{
	public enum CreationStep
	{
		Idle,
		Name,
		Outfit,
		Major,
		LifeGoal,
		Done
	}

	public class UINewCharacterPanelData : UIPanelData
	{
	}
	public partial class UINewCharacterPanel : UIPanel, IController
	{
		public IArchitecture GetArchitecture() => Global.Interface;

		private FSM<CreationStep> mFSM = new FSM<CreationStep>();

		// 各步骤依次出现的顺序
		private static readonly CreationStep[] StepOrder =
		{
			CreationStep.Idle,
			CreationStep.Name,
			CreationStep.Major,
			CreationStep.LifeGoal,
			CreationStep.Outfit,
			CreationStep.Done,
		};

		private const float FadeInDuration = 0.3f;
		private const float FadeOutDuration = 0.2f;

		// 角色立绘随创建进度渐显（用0-255直觉值换算成0-1）：
		// Name 120 -> Major 200 -> LifeGoal 255；Outfit 换Character的图(下一步做)
		private const float CharacterAlphaName = 120f / 255f;
		private const float CharacterAlphaMajor = 200f / 255f;
		private const float CharacterAlphaLifeGoal = 255f / 255f;
		private const float CharacterAlphaFadeDuration = 1f;
		// Outfit选择时Character换立绘：淡出→换图→淡入，每半程时长
		private const float CharacterSpriteFadeDuration = 0.2f;

		// Dropdown第0项是"请选择"占位，没选时Confirm不可点
		private const string DropdownPlaceholder = "- Select -";

		// Dropdown选项下标 -> 配表id
		private readonly List<int> _majorIds = new List<int>();
		private readonly List<int> _lifeGoalIds = new List<int>();

		// 各步骤下名为Confirm的按钮，OnInit时按名字从子物体里找
		private Button _nameConfirmBtn;
		private Button _majorConfirmBtn;
		private Button _lifeGoalConfirmBtn;
		private Button _outfitConfirmBtn;

		// Outfit当前预览选中的id，-1表示还没选；点Confirm才真正提交并推进
		private int _selectedOutfitId = -1;

		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UINewCharacterPanelData ?? new UINewCharacterPanelData();

			SetUpFsm();
			SetUpNameStep();
			SetUpOutfitStep();
			SetUpDropdownStep(MajorDropdown, MajorOptions(), _majorIds,
				out _majorConfirmBtn, Major.gameObject, OnMajorConfirmed);
			SetUpDropdownStep(LifeGoalDropdown, LifeGoalOptions(), _lifeGoalIds,
				out _lifeGoalConfirmBtn, LifeGoal.gameObject, OnLifeGoalConfirmed);

			// 面板打开时先把所有步骤的物体都隐藏，再由 FSM 负责逐个淡入
			HideAllStepObjectsImmediate();
		}

		protected override void OnOpen(IUIData uiData = null)
		{
			// 创角界面的BGM(开局进入时淡入)
			BgmPlayer.Play("Sound/yume");

			// 一开始角色立绘就停在120(不淡入)，之后每进一步渐渐提亮
			SetCharacterAlphaImmediate(CharacterAlphaName);
			mFSM.ChangeState(CreationStep.Name); // 从第一步开始问
		}

		public void ChangeState(CreationStep newState)
		{
			mFSM.ChangeState(newState);
		}

		private void SetUpFsm()
		{
			mFSM.AddState(CreationStep.Idle, new StateIdle(mFSM, this));
			mFSM.AddState(CreationStep.Name, new StateName(mFSM, this));
			mFSM.AddState(CreationStep.Outfit, new StateOutfit(mFSM, this));
			mFSM.AddState(CreationStep.Major, new StateMajor(mFSM, this));
			mFSM.AddState(CreationStep.LifeGoal, new StateLifeGoal(mFSM, this));
			mFSM.AddState(CreationStep.Done, new StateDone(mFSM, this));
			mFSM.StartState(CreationStep.Idle);
		}

		#region 各步骤的输入控件初始化

		// 名字：输入为空时Confirm不可点
		private void SetUpNameStep()
		{
			_nameConfirmBtn = FindConfirmButton(UserName);

			NameInput.onValueChanged.RemoveAllListeners();
			NameInput.onValueChanged.AddListener(_ => RefreshNameConfirmInteractable());

			if (_nameConfirmBtn != null)
			{
				_nameConfirmBtn.onClick.RemoveAllListeners();
				_nameConfirmBtn.onClick.AddListener(() =>
				{
					SfxPlayer.Play("Sound/SFX/click3");
					OnNameConfirmed(NameInput.text);
				});
			}
			RefreshNameConfirmInteractable();
		}

		// 选项按钮的图保持prefab里自己的，不再从表覆盖。点按钮=把Character立绘换成该服装的图(带淡入淡出)，
		// 只是预览、不推进；玩家点Outfit下的Confirm才算这步完成
		private void SetUpOutfitStep()
		{
			var configs = TableManager.Instance.Tables.TbOutfit.DataList;
			var buttons = OutfitOptions.GetComponentsInChildren<Button>(true);
			if (buttons.Length != configs.Count)
			{
				Debug.LogError($"[UINewCharacterPanel] Outfit选项按钮数({buttons.Length})与TbOutift行数({configs.Count})不一致");
			}

			int count = Mathf.Min(buttons.Length, configs.Count);
			for (int i = 0; i < count; i++)
			{
				var cfg = configs[i];
				buttons[i].onClick.RemoveAllListeners();
				buttons[i].onClick.AddListener(() =>
				{
					SfxPlayer.Play("Sound/SFX/click3");
					PreviewOutfit(cfg.Id, cfg.Asset);
				});
			}

			// Confirm在Outfit父物体下(与OutfitOptions同级)，没选前不可点
			_outfitConfirmBtn = FindConfirmButton(Outfit);
			if (_outfitConfirmBtn != null)
			{
				_outfitConfirmBtn.interactable = false;
				_outfitConfirmBtn.onClick.RemoveAllListeners();
				_outfitConfirmBtn.onClick.AddListener(() =>
				{
					SfxPlayer.Play("Sound/SFX/click3");
					OnOutfitConfirmed();
				});
			}
		}

		// Dropdown步骤通用：填选项(第0项占位) + 接Confirm + 没选时Confirm不可点
		private void SetUpDropdownStep(TMP_Dropdown dropdown, List<string> optionNames, List<int> idList,
			out Button confirmBtn, GameObject stepRoot, System.Action<int> onConfirmed)
		{
			dropdown.ClearOptions();
			var options = new List<string> { DropdownPlaceholder };
			options.AddRange(optionNames);
			dropdown.AddOptions(options);
			dropdown.SetValueWithoutNotify(0);

			confirmBtn = FindConfirmButton(stepRoot);
			var btn = confirmBtn; // out参数不能在lambda里捕获，转存一份

			dropdown.onValueChanged.RemoveAllListeners();
			dropdown.onValueChanged.AddListener(value =>
			{
				SfxPlayer.Play("Sound/SFX/click3");
				if (btn != null) btn.interactable = value > 0;
			});

			if (btn != null)
			{
				btn.interactable = false; // 初始没选
				btn.onClick.RemoveAllListeners();
				btn.onClick.AddListener(() =>
				{
					int index = dropdown.value - 1; // 减掉占位项
					if (index < 0 || index >= idList.Count) return;
					SfxPlayer.Play("Sound/SFX/click3");
						onConfirmed(idList[index]);
				});
			}
		}

		// 从TbMajor读专业名，同时记下下标->id的对应
		private List<string> MajorOptions()
		{
			_majorIds.Clear();
			var names = new List<string>();
			foreach (var cfg in TableManager.Instance.Tables.TbMajor.DataList)
			{
				_majorIds.Add(cfg.Id);
				names.Add(cfg.Name);
			}
			return names;
		}

		private List<string> LifeGoalOptions()
		{
			_lifeGoalIds.Clear();
			var names = new List<string>();
			foreach (var cfg in TableManager.Instance.Tables.TbLifeGoal.DataList)
			{
				_lifeGoalIds.Add(cfg.Id);
				names.Add(cfg.Name);
			}
			return names;
		}

		private void RefreshNameConfirmInteractable()
		{
			if (_nameConfirmBtn != null)
			{
				_nameConfirmBtn.interactable = !string.IsNullOrWhiteSpace(NameInput.text);
			}
		}

		// 步骤物体下名为Confirm的按钮（Designer里没绑，按名字找）
		private Button FindConfirmButton(GameObject stepRoot)
		{
			if (stepRoot == null) return null;
			foreach (var button in stepRoot.GetComponentsInChildren<Button>(true))
			{
				if (button.name == "Confirm") return button;
			}
			Debug.LogWarning($"[UINewCharacterPanel] {stepRoot.name} 下没有找到名为Confirm的Button");
			return null;
		}

		#endregion

		# region FSM
		private class StateIdle : AbstractState<CreationStep, UINewCharacterPanel>
		{
			public StateIdle(FSM<CreationStep> fsm, UINewCharacterPanel target) : base(fsm, target)
			{
			}

			protected override void OnEnter()
			{
				base.OnEnter();
				Debug.Log("Idle State");
			}
		}

		private class StateName : AbstractState<CreationStep, UINewCharacterPanel>
		{
			public StateName(FSM<CreationStep> fsm, UINewCharacterPanel target) : base(fsm, target)
			{
			}

			protected override void OnEnter()
			{
				Debug.Log("Name State");
				mOwner.ShowStepObjects(mOwner.GetStepObjects(CreationStep.Name));
				mOwner.ApplyStepAlpha(CreationStep.Name);
			}

			protected override void OnExit()
			{
				mOwner.HideStepObjects(mOwner.GetStepObjects(CreationStep.Name));
			}
		}

		private class StateOutfit : AbstractState<CreationStep, UINewCharacterPanel>
		{
			public StateOutfit(FSM<CreationStep> fsm, UINewCharacterPanel target) : base(fsm, target)
			{
			}

			protected override void OnEnter()
			{
				Debug.Log("Outfit State");
				mOwner.ShowStepObjects(mOwner.GetStepObjects(CreationStep.Outfit));
			}

			protected override void OnExit()
			{
				mOwner.HideStepObjects(mOwner.GetStepObjects(CreationStep.Outfit));
			}
		}

		private class StateMajor : AbstractState<CreationStep, UINewCharacterPanel>
		{
			public StateMajor(FSM<CreationStep> fsm, UINewCharacterPanel target) : base(fsm, target)
			{
			}

			protected override void OnEnter()
			{
				Debug.Log("Major State");
				mOwner.ShowStepObjects(mOwner.GetStepObjects(CreationStep.Major));
				mOwner.ApplyStepAlpha(CreationStep.Major);
			}

			protected override void OnExit()
			{
				mOwner.HideStepObjects(mOwner.GetStepObjects(CreationStep.Major));
			}
		}

		private class StateLifeGoal : AbstractState<CreationStep, UINewCharacterPanel>
		{
			public StateLifeGoal(FSM<CreationStep> fsm, UINewCharacterPanel target) : base(fsm, target)
			{
			}

			protected override void OnEnter()
			{
				Debug.Log("LifeGoal State");
				mOwner.ShowStepObjects(mOwner.GetStepObjects(CreationStep.LifeGoal));
				mOwner.ApplyStepAlpha(CreationStep.LifeGoal);
			}

			protected override void OnExit()
			{
				mOwner.HideStepObjects(mOwner.GetStepObjects(CreationStep.LifeGoal));
			}
		}

		private class StateDone : AbstractState<CreationStep, UINewCharacterPanel>
		{
			public StateDone(FSM<CreationStep> fsm, UINewCharacterPanel target) : base(fsm, target)
			{
			}

			protected override void OnEnter()
			{
				mOwner.OnCreationDone();
			}
		}

		# endregion

		#region 每步的回答确认

		private void OnNameConfirmed(string value)
		{
			if (mFSM.CurrentStateId != CreationStep.Name) return;
			if (string.IsNullOrWhiteSpace(value)) return;

			this.GetModel<PlayerModel>().SetCharacterName(value);
			mFSM.ChangeState(CreationStep.Major);
		}

		// 点服装选项：把Character立绘换成该服装的图(带淡入淡出)做预览，并让Confirm可点。只预览、不推进
		private void PreviewOutfit(int outfitId, string asset)
		{
			if (mFSM.CurrentStateId != CreationStep.Outfit) return;

			_selectedOutfitId = outfitId;

			var sprite = string.IsNullOrEmpty(asset) ? null : Resources.Load<Sprite>(asset);
			if (sprite == null)
				Debug.LogWarning($"[UINewCharacterPanel] 加载不到服装立绘: {asset}（outfit id={outfitId}）");
			SwapCharacterSpriteWithFade(sprite);

			if (_outfitConfirmBtn != null) _outfitConfirmBtn.interactable = true;
		}

		// 点Outfit的Confirm：提交所选服装，进入Done
		private void OnOutfitConfirmed()
		{
			if (mFSM.CurrentStateId != CreationStep.Outfit) return;
			if (_selectedOutfitId < 0) return;

			this.GetModel<PlayerModel>().SetOutfit(_selectedOutfitId);
			mFSM.ChangeState(CreationStep.Done);
		}

		private void OnMajorConfirmed(int majorId)
		{
			if (mFSM.CurrentStateId != CreationStep.Major) return;

			this.GetModel<PlayerModel>().SetMajor(majorId);
			mFSM.ChangeState(CreationStep.LifeGoal);
		}

		private void OnLifeGoalConfirmed(int lifeGoalId)
		{
			if (mFSM.CurrentStateId != CreationStep.LifeGoal) return;

			this.GetModel<PlayerModel>().SetLifeGoal(lifeGoalId);
			mFSM.ChangeState(CreationStep.Outfit);
		}

		#endregion

		#region 角色立绘渐显（DOTween）

		// 每进入一步把角色立绘提亮到该步的透明度。Outfit不在这(它下一步改成换Character的图)
		private void ApplyStepAlpha(CreationStep step)
		{
			switch (step)
			{
				case CreationStep.Name: TweenCharacterAlpha(CharacterAlphaName); break;
				case CreationStep.Major: TweenCharacterAlpha(CharacterAlphaMajor); break;
				case CreationStep.LifeGoal: TweenCharacterAlpha(CharacterAlphaLifeGoal); break;
			}
		}

		private void TweenCharacterAlpha(float alpha)
		{
			if (Character == null) return;
			Character.DOKill();
			Character.DOFade(alpha, CharacterAlphaFadeDuration).SetEase(Ease.OutSine);
		}

		private void SetCharacterAlphaImmediate(float alpha)
		{
			if (Character == null) return;
			Character.DOKill();
			var color = Character.color;
			color.a = alpha;
			Character.color = color;
		}

		// 换服装立绘：淡出 -> 换图 -> 淡回全不透明(255)
		private void SwapCharacterSpriteWithFade(Sprite sprite)
		{
			if (Character == null) return;

			Character.DOKill();
			DOTween.Sequence()
				.Append(Character.DOFade(0f, CharacterSpriteFadeDuration))
				.AppendCallback(() => Character.sprite = sprite)
				.Append(Character.DOFade(CharacterAlphaLifeGoal, CharacterSpriteFadeDuration).SetEase(Ease.OutSine));
		}

		#endregion

		#region 步骤 <-> UI 物体 映射与显示/隐藏动画

		private GameObject[] GetStepObjects(CreationStep step)
		{
			switch (step)
			{
				case CreationStep.Name:
					return new[] { UserName };
				case CreationStep.Outfit:
					return new[] { Outfit };
				case CreationStep.Major:
					return new[] { Major.gameObject };
				case CreationStep.LifeGoal:
					return new[] { LifeGoal.gameObject };
				case CreationStep.Idle:
				case CreationStep.Done:
				default:
					// Idle / Done 没有独立的 UI 物体
					return System.Array.Empty<GameObject>();
			}
		}

		private void HideAllStepObjectsImmediate()
		{
			foreach (var step in StepOrder)
			{
				foreach (var go in GetStepObjects(step))
				{
					if (go == null) continue;
					GetOrAddCanvasGroup(go).alpha = 0f;
					go.SetActive(false);
				}
			}
		}

		private void ShowStepObjects(GameObject[] objects)
		{
			foreach (var go in objects)
			{
				if (go == null) continue;

				var canvasGroup = GetOrAddCanvasGroup(go);
				canvasGroup.DOKill();
				canvasGroup.alpha = 0f;
				go.SetActive(true);
				canvasGroup.DOFade(1f, FadeInDuration).SetEase(Ease.OutSine);
			}
		}

		private void HideStepObjects(GameObject[] objects)
		{
			foreach (var go in objects)
			{
				if (go == null) continue;

				var canvasGroup = GetOrAddCanvasGroup(go);
				canvasGroup.DOKill();
				canvasGroup.DOFade(0f, FadeOutDuration)
					.SetEase(Ease.OutQuad)
					.OnComplete(() => go.SetActive(false));
			}
		}

		private CanvasGroup GetOrAddCanvasGroup(GameObject go)
		{
			var canvasGroup = go.GetComponent<CanvasGroup>();
			if (canvasGroup == null)
			{
				canvasGroup = go.AddComponent<CanvasGroup>();
			}
			return canvasGroup;
		}

		private void KillAllStepTweens()
		{
			foreach (var step in StepOrder)
			{
				foreach (var go in GetStepObjects(step))
				{
					if (go == null) continue;
					var canvasGroup = go.GetComponent<CanvasGroup>();
					if (canvasGroup != null) canvasGroup.DOKill();
				}
			}
		}

		#endregion

		protected override void OnShow()
		{
		}

		protected override void OnHide()
		{
		}

		protected override void OnClose()
		{
			KillAllStepTweens();
			if (Character != null) Character.DOKill();
		}

		// 创建完成：进入HomePanel并关闭自己
		// 用StartCurrentScene而不是Start(this)驱动异步打开——本面板马上要CloseSelf销毁，
		// 协程挂在自己身上会跟着中断
		private void OnCreationDone()
		{
			Debug.Log("[UINewCharacterPanel] Character creation done.");

			// 走到Done才算真正建好角色；中途退出不会置这个标记，下次进游戏会重新创角
			this.GetModel<PlayerModel>().MarkCharacterCreated();

			// 新角色的专业/状态/日期同步给网页端，不用等到第一次月结算
			this.GetSystem<PlayFabSyncSystem>().UploadPlayerState();

			// 黑屏遮住创角界面的消失，再淡出到剧情。
			// 剧情结束后的"黑屏->回主界面"由PlotSystem统一处理，这里只说明结束后去哪
			this.GetSystem<ScreenTransitionSystem>().FadeThrough(onBlackout: () =>
			{
				CloseSelf();

				this.SendCommand(new PlayPlotCommand(PlotTrigger.OnCreationDone,
					onFinished: () => UIKit.OpenPanelAsync<UIHomePanel>().ToAction().StartCurrentScene()));
			});
		}
	}
}
