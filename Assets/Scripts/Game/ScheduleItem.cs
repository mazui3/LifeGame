using cfg.Data;
using UnityEngine;
using QFramework;
using UnityEngine.EventSystems;

// 1.请在菜单 编辑器扩展/Namespace Settings 里设置命名空间
// 2.命名空间更改后，生成代码之后，需要把逻辑代码文件（非 Designer）的命名空间手动更改
namespace QFramework.Example
{
	public partial class ScheduleItem : ViewController, IBeginDragHandler, IDragHandler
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
		
		public void OnBeginDrag(PointerEventData eventData)
		{
			var icon = ScheduleDragIcon.Create(dragIconPrefab, _rootCanvas, ScheduleConfig.Id, eventData.position);

			// 核心：把本次拖拽的“承载对象”重定向为icon
			// 之后EventSystem派发OnDrag/OnEndDrag时，目标是icon而不是这个原始Item
			eventData.pointerDrag = icon.gameObject;
		}

		// 空实现，但必须有：EventSystem用GetEventHandler<IDragHandler>决定谁是pointerDrag，
		// 没有IDragHandler的物体连OnBeginDrag都收不到。实际拖拽已在OnBeginDrag里移交给icon
		public void OnDrag(PointerEventData eventData) { }
	}
}
