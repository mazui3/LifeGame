using System.Collections.Generic;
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
		Hairstyle,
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
			CreationStep.Hairstyle,
			CreationStep.Outfit,
			CreationStep.Major,
			CreationStep.LifeGoal,
			CreationStep.Done,
		};

		private const float FadeInDuration = 0.3f;
		private const float FadeOutDuration = 0.2f;

		// Dropdown第0项是"请选择"占位，没选时Confirm不可点
		private const string DropdownPlaceholder = "- Select -";

		// Dropdown选项下标 -> 配表id
		private readonly List<int> _majorIds = new List<int>();
		private readonly List<int> _lifeGoalIds = new List<int>();

		// 各步骤下名为Confirm的按钮，OnInit时按名字从子物体里找
		private Button _nameConfirmBtn;
		private Button _majorConfirmBtn;
		private Button _lifeGoalConfirmBtn;

		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UINewCharacterPanelData ?? new UINewCharacterPanelData();

			SetUpFsm();
			SetUpNameStep();
			SetUpHairstyleStep();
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
			mFSM.AddState(CreationStep.Hairstyle, new StateHairstyle(mFSM, this));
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
				_nameConfirmBtn.onClick.AddListener(() => OnNameConfirmed(NameInput.text));
			}
			RefreshNameConfirmInteractable();
		}

		// 发型：prefab里写死3个选项按钮，按层级顺序与TbHairstyle的行一一对应，
		// 图从表里的Asset路径load进按钮自己的Image，点击即选中并进入下一步(不需要Confirm)
		private void SetUpHairstyleStep()
		{
			var configs = TableManager.Instance.Tables.TbHairstyle.DataList;
			var buttons = HairstyleOptions.GetComponentsInChildren<Button>(true);
			if (buttons.Length != configs.Count)
			{
				Debug.LogError($"[UINewCharacterPanel] Hairstyle选项按钮数({buttons.Length})与TbHairstyle行数({configs.Count})不一致");
			}

			int count = Mathf.Min(buttons.Length, configs.Count);
			for (int i = 0; i < count; i++)
			{
				var cfg = configs[i]; // 闭包里要用，不能直接用循环变量i去索引
				SetButtonSprite(buttons[i], cfg.Asset);
				buttons[i].onClick.RemoveAllListeners();
				buttons[i].onClick.AddListener(() => SelectHairstyle(cfg.Id));
			}
		}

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
				SetButtonSprite(buttons[i], cfg.Asset);
				buttons[i].onClick.RemoveAllListeners();
				buttons[i].onClick.AddListener(() => SelectOutfit(cfg.Id));
			}
		}

		// 表里的Asset是Resources相对路径(如Sprites/Hairstyle1)，不带扩展名
		private void SetButtonSprite(Button button, string resourcesPath)
		{
			if (button.image == null) return;

			var sprite = string.IsNullOrEmpty(resourcesPath) ? null : Resources.Load<Sprite>(resourcesPath);
			if (sprite == null)
			{
				Debug.LogWarning($"[UINewCharacterPanel] 加载不到图片: {resourcesPath}（{button.name}）");
				return;
			}
			button.image.sprite = sprite;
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
			}

			protected override void OnExit()
			{
				mOwner.HideStepObjects(mOwner.GetStepObjects(CreationStep.Name));
			}
		}

		private class StateHairstyle : AbstractState<CreationStep, UINewCharacterPanel>
		{
			public StateHairstyle(FSM<CreationStep> fsm, UINewCharacterPanel target) : base(fsm, target)
			{
			}

			protected override void OnEnter()
			{
				Debug.Log("Hairstyle State");
				mOwner.ShowStepObjects(mOwner.GetStepObjects(CreationStep.Hairstyle));
			}

			protected override void OnExit()
			{
				mOwner.HideStepObjects(mOwner.GetStepObjects(CreationStep.Hairstyle));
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
			mFSM.ChangeState(CreationStep.Hairstyle);
		}

		// 由SetUpHairstyleStep接到三个选项按钮上
		public void SelectHairstyle(int hairstyleId)
		{
			if (mFSM.CurrentStateId != CreationStep.Hairstyle) return;

			this.GetModel<PlayerModel>().SetHairstyle(hairstyleId);
			mFSM.ChangeState(CreationStep.Outfit);
		}

		// 由SetUpOutfitStep接到三个选项按钮上
		public void SelectOutfit(int outfitId)
		{
			if (mFSM.CurrentStateId != CreationStep.Outfit) return;

			this.GetModel<PlayerModel>().SetOutfit(outfitId);
			mFSM.ChangeState(CreationStep.Major);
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
			mFSM.ChangeState(CreationStep.Done);
		}

		#endregion

		#region 步骤 <-> UI 物体 映射与显示/隐藏动画

		private GameObject[] GetStepObjects(CreationStep step)
		{
			switch (step)
			{
				case CreationStep.Name:
					return new[] { UserName };
				case CreationStep.Hairstyle:
					return new[] { Hairstyle };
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
		}

		// 创建完成：进入HomePanel并关闭自己
		// 用StartCurrentScene而不是Start(this)驱动异步打开——本面板马上要CloseSelf销毁，
		// 协程挂在自己身上会跟着中断
		private void OnCreationDone()
		{
			Debug.Log("[UINewCharacterPanel] Character creation done.");
			UIKit.OpenPanelAsync<UIHomePanel>().ToAction().StartCurrentScene();
			CloseSelf();
		}
	}
}
