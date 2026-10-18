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

		[SerializeField] private TMP_Text explanationText; // 子物体Explaination上的文本

		public void Show(ScheduleConfig config)
		{
			if (config == null) return;
			explanationText.text = BuildText(config);
			gameObject.SetActive(true);
		}

		public void Hide()
		{
			gameObject.SetActive(false);
		}

		// TODO: 得失文案待定。先用Name占位，之后把这里换成真正解释得失的文本
		// （需要别的字段/表就从config或TableManager里取）。
		private static string BuildText(ScheduleConfig config)
		{
			return config.Name;
		}
	}
}
