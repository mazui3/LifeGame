using cfg.Data;
using PlayFab.EconomyModels;
using UnityEngine;
using QFramework;
using UnityEngine.EventSystems;

// 1.请在菜单 编辑器扩展/Namespace Settings 里设置命名空间
// 2.命名空间更改后，生成代码之后，需要把逻辑代码文件（非 Designer）的命名空间手动更改
namespace QFramework.Example
{
	public partial class ScheduleItem : ViewController, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
	{
		[SerializeField] private ScheduleDragIcon dragIconPrefab;

		public ScheduleConfig ScheduleConfig { get; private set; }
		private Canvas _rootCanvas;

		private void Awake()
		{
			_rootCanvas = GetComponentInParent<Canvas>();
		}

		public void Bind(ScheduleConfig scheduleConfig)
		{
			ScheduleConfig = scheduleConfig;
			// 刷新小册子这一行的图标/文字

			Name.text = scheduleConfig.Name;
			// TimeCondition是List，直接ToString只会打出类型名；Join会对每个枚举取名字，多个时用/分隔
			TimeFrame.text = string.Join("/", scheduleConfig.TimeCondition);
		}

		// 点击这一行就生成一个跟随鼠标的icon，接着再点日历格子才算挂上（逻辑在ScheduleDragIcon里）
		public void OnPointerClick(PointerEventData eventData)
		{
			var sprite = string.IsNullOrEmpty(ScheduleConfig.Icon)
				? null
				: Resources.Load<Sprite>(ScheduleConfig.Icon);
			ScheduleDragIcon.Create(dragIconPrefab, _rootCanvas, ScheduleConfig.Id, eventData.position, sprite);
			SfxPlayer.Play("Sound/SFX/click3");

			// 开始拖了就把note收起来：接下来进入拖拽态，hover也会被抑制
			if (ScheduleNote.Instance != null) ScheduleNote.Instance.Hide();
		}

		// hover时弹出说明条。但正拖着一个schedule的icon时不弹，免得画面太乱
		public void OnPointerEnter(PointerEventData eventData)
		{
			if (ScheduleDragIcon.Active) return;
			if (ScheduleNote.Instance != null) ScheduleNote.Instance.Show(ScheduleConfig);
		}

		public void OnPointerExit(PointerEventData eventData)
		{
			if (ScheduleNote.Instance != null) ScheduleNote.Instance.Hide();
		}
	}
}
