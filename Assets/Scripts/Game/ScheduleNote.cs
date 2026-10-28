using System.Text;
using cfg.Data;
using TMPro;
using UnityEngine;

namespace QFramework.Example
{
	// hover某个ScheduleItem时弹出的说明条（解释这条日程的内容/得失）。
	// 全程同时只需要一个，所以用静态Instance统一访问；由UICalendarPanel在OnInit里把
	// 面板里留的这一个登记进来——不走Awake自注册，是因为这物体默认可能是隐藏的，
	// 隐藏GameObject的Awake不会执行。
	public class ScheduleNote : MonoBehaviour
	{
		public static ScheduleNote Instance { get; set; }

		[SerializeField] private TMP_Text explanationText; // 子物体Explaination上的文本（需开启Rich Text）

		// 得失文案配色：增(++)红、减(--)绿。默认值即需求给的F95F84 / 75DA90，可在Inspector里调
		[SerializeField] private Color increaseColor = new Color(0xF9 / 255f, 0x5F / 255f, 0x84 / 255f);
		[SerializeField] private Color decreaseColor = new Color(0x75 / 255f, 0xDA / 255f, 0x90 / 255f);

		// 跟随鼠标时相对光标的屏幕像素偏移。默认往右下：右(+x) + 下(-y，屏幕坐标y朝上)，
		// 配合下面把pivot设成左上角，整条note就从光标右下方展开（星露谷那种tooltip）。
		[SerializeField] private Vector2 cursorOffset = new Vector2(16f, -16f);

		private RectTransform _rect;
		private RectTransform _canvasRect; // 转屏幕坐标用的根Canvas的rect
		private Camera _uiCamera;          // Overlay模式为null

		private void Awake()
		{
			_rect = (RectTransform)transform;
			// pivot放到左上角：这样把pivot贴到"光标右下"后，note的身体自然朝右下铺开，
			// 不会盖住光标本身。位置每帧由FollowCursor驱动，改pivot不影响最终摆放。
			_rect.pivot = new Vector2(0f, 1f);
		}

		public void Show(ScheduleConfig config)
		{
			if (config == null) return;
			explanationText.text = BuildText(config);
			gameObject.SetActive(true);
			FollowCursor(); // 立刻摆到光标处，避免激活当帧先在旧位置闪一下
		}

		public void Hide()
		{
			gameObject.SetActive(false);
		}

		// 显示期间每帧跟随鼠标。Update在物体inactive时本来就不跑，所以不用额外判显隐。
		private void Update()
		{
			FollowCursor();
		}

		// 屏幕坐标(鼠标+偏移) → 根Canvas本地坐标 → 世界坐标，直接设transform.position。
		// 用世界坐标而不是anchoredPosition：note嵌在ScheduleBook下，这样摆位不受父物体
		// 位移/锚点影响，和ScheduleDragIcon跟手是同一套转换。
		private void FollowCursor()
		{
			EnsureCanvas();
			if (_canvasRect == null) return;

			Vector2 screenPos = (Vector2)Input.mousePosition + cursorOffset;
			if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPos, _uiCamera, out var localPoint))
			{
				transform.position = _canvasRect.TransformPoint(localPoint);
			}
		}

		// Canvas懒取：note默认隐藏，Awake时父级链路不一定就绪，首次Show后再缓存即可。
		private void EnsureCanvas()
		{
			if (_canvasRect != null) return;

			var canvas = GetComponentInParent<Canvas>();
			if (canvas == null) return;
			canvas = canvas.rootCanvas; // 用最顶层Canvas，拿到的是整屏rect，转换才准

			_canvasRect = canvas.transform as RectTransform;
			_uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
		}

		// 把这条日程的得失拼成多行富文本：每行一项，形如 <color=#F95F84>Health++</color>。
		// 增减方向来自ScheduleSystem.GetEffectPreview汇总出的净值(正=增→++红，负=减→--绿)。
		// 没有任何得失时退回只显示日程名。
		private string BuildText(ScheduleConfig config)
		{
			var previews = Global.Interface.GetSystem<ScheduleSystem>().GetEffectPreview(config);
			if (previews.Count == 0) return config.Name;

			var sb = new StringBuilder();
			for (int i = 0; i < previews.Count; i++)
			{
				var (name, amount) = previews[i];
				Color color = amount > 0 ? increaseColor : decreaseColor;
				string arrows = amount > 0 ? "++" : "--";
				if (i > 0) sb.Append('\n');
				sb.Append($"{name}<color=#{ColorUtility.ToHtmlStringRGB(color)}>{arrows}</color>");
			}
			return sb.ToString();
		}
	}
}
