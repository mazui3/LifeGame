using System;
using System.Collections.Generic;
using UnityEngine;
using QFramework;

namespace QFramework.Example
{
	public class UIPromptPanelData : UIPanelData
	{
	}

	// 靠近可交互物体时浮现"提示"按钮，按下才执行（对话/出门等，不自动触发）。
	// 鼠标点击为主：屏幕上可能同时有多个物体在范围内，就给每个各生成一个按钮，玩家点哪个执行哪个。
	//
	// 世界物体(MapDialogTrigger/MapDoor等)用静态 Show/Hide 登记，本面板持有 zone→按钮 的对应，
	// 每帧把各按钮用WorldToScreenPoint摆到对应物体头顶；对话中全部隐藏。
	// 注意：面板根节点不要放会挡射线的全屏Graphic，只有按钮本身可交互，否则会挡住点击移动/点其他物体。
	public partial class UIPromptPanel : UIPanel, IController
	{
		public IArchitecture GetArchitecture() => Global.Interface;

		[Tooltip("提示按钮预制体(带PromptButton脚本)：每个在范围内的物体生成一个，浮在它头顶。在Inspector挂上")]
		[SerializeField] private PromptButton promptButtonPrefab;
		[Tooltip("生成的按钮挂在这个父节点下，留空则挂在面板自身")]
		[SerializeField] private RectTransform buttonContainer;
		[Tooltip("按钮相对物体锚点的纵向偏移(像素)，抬到头顶上方")]
		[SerializeField] private float verticalOffset = 80f;
		[Tooltip("按钮离屏幕边界至少留多少像素")]
		[SerializeField] private float screenPadding = 20f;

		// 一个活跃zone对应一个已生成的按钮
		private class Entry
		{
			public Transform Anchor;
			public Action OnPress;
			public PromptButton Button;
			public RectTransform Rect;
		}

		private readonly Dictionary<Component, Entry> _entries = new Dictionary<Component, Entry>();
		private Camera _camera;

		#region 静态入口：世界物体用这两个，内部负责取/开面板

		// 面板是异步开的，拿不到即时实例；开好前来的请求先缓存，OnOpen后统一补登记
		private static UIPromptPanel _instance;
		private static bool _opening;

		private class PendingReq
		{
			public Transform Anchor;
			public PromptKind Kind;
			public Action OnPress;
		}

		private static readonly Dictionary<Component, PendingReq> _pending
			= new Dictionary<Component, PendingReq>();

		// owner进范围：面板开着就直接登记；没开就缓存请求并异步把面板叫出来
		public static void Show(Component owner, Transform anchor, PromptKind kind, Action onPress)
		{
			if (owner == null || anchor == null) return;

			if (_instance != null)
			{
				_instance.Register(owner, anchor, kind, onPress);
				return;
			}

			_pending[owner] = new PendingReq { Anchor = anchor, Kind = kind, OnPress = onPress };
			if (!_opening)
			{
				_opening = true;
				UIKit.OpenPanelAsync<UIPromptPanel>(UILevel.Common).ToAction().StartCurrentScene();
			}
		}

		// owner出范围/销毁：面板开着就撤按钮；还没开就取消缓存的请求
		public static void Hide(Component owner)
		{
			if (owner == null) return;

			if (_instance != null) _instance.Unregister(owner);
			else _pending.Remove(owner);
		}

		#endregion

		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIPromptPanelData ?? new UIPromptPanelData();
			if (buttonContainer == null) buttonContainer = transform as RectTransform;
		}

		protected override void OnOpen(IUIData uiData = null)
		{
			if (uiData is UIPromptPanelData newData) mData = newData;
			_camera = Camera.main;

			_instance = this;
			_opening = false;
			FlushPending();
		}

		// 把面板开好之前缓存的请求补登记（期间已离开的会在Hide时被移除，不在这里）
		private void FlushPending()
		{
			if (_pending.Count == 0) return;

			foreach (var kv in _pending)
				Register(kv.Key, kv.Value.Anchor, kv.Value.Kind, kv.Value.OnPress);
			_pending.Clear();
		}

		// owner进范围：给它生成一个提示按钮。重复Register同一owner只更新其锚点/用途/回调
		public void Register(Component owner, Transform anchor, PromptKind kind, Action onPress)
		{
			if (owner == null || anchor == null) return;
			if (promptButtonPrefab == null)
			{
				Debug.LogError("[UIPromptPanel] 没挂promptButtonPrefab，生成不了提示按钮");
				return;
			}

			if (_entries.TryGetValue(owner, out var entry))
			{
				entry.Anchor = anchor;
				entry.OnPress = onPress;
				entry.Button.SetKind(kind);
				return;
			}

			var button = Instantiate(promptButtonPrefab, buttonContainer);
			button.SetKind(kind);
			entry = new Entry
			{
				Anchor = anchor,
				OnPress = onPress,
				Button = button,
				Rect = button.GetComponent<RectTransform>()
			};
			// 闭包捕获entry：点按时调它当前的OnPress(即使后来被Register更新过也对)
			button.Button.onClick.AddListener(() => entry.OnPress?.Invoke());
			_entries[owner] = entry;
		}

		// owner出范围/销毁：销毁它的按钮
		public void Unregister(Component owner)
		{
			if (owner == null) return;
			if (!_entries.TryGetValue(owner, out var entry)) return;

			if (entry.Button != null) Destroy(entry.Button.gameObject);
			_entries.Remove(owner);
		}

		// 每帧把每个按钮摆到对应物体头顶。相机会zoom/切图，锚的是世界坐标要逐帧算。
		// 对话进行中(IsTalking)、或建筑面板(UIBuildingPanel)开着时整批隐藏——这些是全屏面板，
		// 世界跟随按钮的Canvas层级比它们高，不藏会浮在面板上面
		private void LateUpdate()
		{
			if (_camera == null) _camera = Camera.main;
			bool suppress = this.GetSystem<DialogSystem>().IsTalking
			                || UIKit.GetPanel<UIBuildingPanel>() != null;

			foreach (var entry in _entries.Values)
			{
				if (entry.Button == null) continue;

				bool show = !suppress && _camera != null && entry.Anchor != null;
				Vector3 screen = default;
				if (show)
				{
					screen = _camera.WorldToScreenPoint(entry.Anchor.position);
					if (screen.z < 0f) show = false; // 锚点转到相机背后了，x/y会翻，直接藏
				}

				if (entry.Button.gameObject.activeSelf != show) entry.Button.gameObject.SetActive(show);
				if (!show) continue;

				entry.Rect.position = ClampToScreen(new Vector2(screen.x, screen.y + verticalOffset), entry.Rect);
			}
		}

		private Vector2 ClampToScreen(Vector2 pos, RectTransform rect)
		{
			Vector2 half = rect.rect.size * 0.5f * rect.lossyScale;
			return new Vector2(
				Mathf.Clamp(pos.x, half.x + screenPadding, Screen.width - half.x - screenPadding),
				Mathf.Clamp(pos.y, half.y + screenPadding, Screen.height - half.y - screenPadding));
		}

		protected override void OnShow()
		{
		}

		protected override void OnHide()
		{
		}

		protected override void OnClose()
		{
			// 面板关掉时按钮随之销毁，清空引用避免残留
			_entries.Clear();
			if (_instance == this) _instance = null;
			_opening = false;
		}
	}
}
