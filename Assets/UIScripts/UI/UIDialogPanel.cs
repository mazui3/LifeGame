using System;
using cfg.Data;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	public class UIDialogPanelData : UIPanelData
	{
		public DialogConfig Config;
		public Transform SpeakerAnchor; // 气泡贴着谁的"脑门"，由触发方提供
		public Transform PlayerTransform;
		public Transform DialogCameraTransform; // 对话vcam的transform，用来一次性判定尾巴左右(见UIDialogPanel)
		public Action OnFinished;
	}

	// 对话气泡：跟着说话者的脑门走，往玩家那一侧偏，尾巴指回说话者。
	// 全屏透明按钮负责"下一句"；文字没打完时点击 = 跳过打字机
	public partial class UIDialogPanel : UIPanel
	{
		// Background(整个气泡) 和 NextButton(全屏透明按钮) 还没做成bind，先在Inspector里拖
		[SerializeField] private RectTransform bubbleRoot;
		
		[Tooltip("气泡相对说话者脑门的横向偏移（像素），会朝玩家那一侧偏")]
		[SerializeField] private float horizontalOffset = 140f;
		[Tooltip("气泡相对说话者脑门的纵向偏移（像素）")]
		[SerializeField] private float verticalOffset = 60f;
		[Tooltip("气泡边缘离屏幕边界至少留多少像素")]
		[SerializeField] private float screenPadding = 20f;

		// 这两个直接从已绑定的控件上取，不用再连一次
		private TypewriterText _typewriter;
		private SpriteFrameAnimator _emojiAnimator;

		private int _lineIndex;
		private Camera _camera;

		// 气泡横向偏向 & 尾巴朝哪侧：开面板时判定一次就固定，不随相机blend每帧重算
		private float _offsetSign;

		private string _pendingEmoji;
		private bool _lineCompleteHandled = true;

		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIDialogPanelData ?? new UIDialogPanelData();

			_typewriter = DialogText.GetComponent<TypewriterText>();
			_emojiAnimator = Emoji.GetComponent<SpriteFrameAnimator>();

			NextButton.onClick.RemoveAllListeners();
			NextButton.onClick.AddListener(OnScreenClicked);
		}

		protected override void OnOpen(IUIData uiData = null)
		{
			if (uiData is UIDialogPanelData newData) mData = newData;

			_camera = Camera.main;

			if (mData.Config == null || mData.Config.Dialogs.Count == 0)
			{
				Debug.LogWarning("[UIDialogPanel] 没有对话内容，直接关闭");
				Finish();
				return;
			}

			// 尾巴/气泡偏向在开面板时判定一次就固定：相机正从地图vcam blend到对话vcam，
			// blend期间主相机的屏幕左右会中途翻转，每帧判会让尾巴/气泡抖。见ComputeFrozenOffsetSign
			_offsetSign = ComputeFrozenOffsetSign();
			ApplyTail();

			_lineIndex = -1;
			ShowNextLine();
		}

		private void LateUpdate()
		{
			// 每帧更新：对话期间相机在zoom，气泡锚的是世界坐标，不跟着算就会飘
			UpdateBubblePosition();
		}

		#region 逐句播放

		private void OnScreenClicked()
		{
			// 文字还没打完 -> 先跳过打字机；打完了 -> 进入下一句
			if (!_typewriter.IsComplete)
			{
				_typewriter.Skip();
				return;
			}

			ShowNextLine();
		}

		private void ShowNextLine()
		{
			_lineIndex++;
			if (_lineIndex >= mData.Config.Dialogs.Count)
			{
				Finish();
				return;
			}

			var line = mData.Config.Dialogs[_lineIndex];

			_typewriter.Play(line.Text);

			// 表情和"可以继续"的提示都等文字打完再出现，见Update里的检查
			_pendingEmoji = line.EmojiIcon;
			_lineCompleteHandled = false;
			_emojiAnimator.Clear();
			CompleteSign.gameObject.SetActive(false);
		}

		private void Update()
		{
			// 打字机不发完成事件，这里轮询：打完的那一刻把表情和继续提示放出来，只做一次
			if (_lineCompleteHandled || !_typewriter.IsComplete) return;

			_lineCompleteHandled = true;
			CompleteSign.gameObject.SetActive(true);

			// 表里用"NA"表示这句没有表情
			bool hasEmoji = !string.IsNullOrEmpty(_pendingEmoji) && _pendingEmoji != "NA";
			if (hasEmoji) _emojiAnimator.Play(_pendingEmoji);
		}

		#endregion

		#region 气泡定位与尾巴朝向

		// 气泡贴在说话者脑门上方，并朝玩家那一侧偏——
		// 那块区域正好是两人之间的空地，既不挡人，也天然朝画面内（玩家一定在画面里）。
		// 位置每帧跟脑门走（相机会zoom），但横向偏向用开面板时定下的_offsetSign，不随blend变
		private void UpdateBubblePosition()
		{
			if (_camera == null || mData?.SpeakerAnchor == null || bubbleRoot == null) return;

			Vector3 speakerScreen = _camera.WorldToScreenPoint(mData.SpeakerAnchor.position);

			var target = new Vector2(
				speakerScreen.x + _offsetSign * horizontalOffset,
				speakerScreen.y + verticalOffset);

			bubbleRoot.position = ClampToScreen(target);
		}

		// 气泡整体不能超出屏幕
		private Vector2 ClampToScreen(Vector2 screenPos)
		{
			Vector2 half = bubbleRoot.rect.size * 0.5f * bubbleRoot.lossyScale;

			return new Vector2(
				Mathf.Clamp(screenPos.x, half.x + screenPadding, Screen.width - half.x - screenPadding),
				Mathf.Clamp(screenPos.y, half.y + screenPadding, Screen.height - half.y - screenPadding));
		}

		// 尾巴指回说话者，用_offsetSign一次性决定、之后不变。
		// 预制体里TailLeft/TailRight已各自摆好位置，这里只切换显示哪一个（不旋转/不镜像）。
		//   _offsetSign>0：玩家在说话者右边，气泡右偏 -> 说话者在气泡左侧 -> 显示TailLeft
		//   _offsetSign<=0：说话者在气泡右侧(或自言自语) -> 显示TailRight
		private void ApplyTail()
		{
			bool speakerOnLeft = _offsetSign > 0f;

			if (TailLeft != null) TailLeft.gameObject.SetActive(speakerOnLeft);
			if (TailRight != null) TailRight.gameObject.SetActive(!speakerOnLeft);
		}

		// 开面板时判定玩家在说话者的哪一侧，定下就固定。
		// 不用主相机：它此刻正从地图vcam blend到对话vcam，屏幕左右会中途翻转导致抖动。
		// 改用对话vcam的朝向——Framing Transposer的旋转是固定的最终朝向，开局即稳定，一次判定就是对的。
		// 没有对话相机时(无blend)退回主相机，同样稳定
		private float ComputeFrozenOffsetSign()
		{
			// 自言自语（没有玩家、就是玩家自己、或没有说话者）不偏移
			if (mData.SpeakerAnchor == null || mData.PlayerTransform == null
				|| mData.PlayerTransform == mData.SpeakerAnchor)
				return 0f;

			Transform camT = mData.DialogCameraTransform != null
				? mData.DialogCameraTransform
				: (_camera != null ? _camera.transform : null);
			if (camT == null) return 0f;

			// 玩家相对说话者在相机右方向上的投影：>0说明玩家在画面右侧
			float side = Vector3.Dot(mData.PlayerTransform.position - mData.SpeakerAnchor.position, camT.right);
			return Mathf.Abs(side) < 0.0001f ? 0f : Mathf.Sign(side);
		}

		#endregion

		private void Finish()
		{
			var callback = mData.OnFinished;
			mData.OnFinished = null;

			_typewriter.Stop();
			_emojiAnimator.Clear();
			CloseSelf();

			callback?.Invoke();
		}

		protected override void OnShow()
		{
		}

		protected override void OnHide()
		{
		}

		protected override void OnClose()
		{
			_typewriter.Stop();
		}
	}
}
