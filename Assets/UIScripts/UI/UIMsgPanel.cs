using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// 通用消息弹窗：按顺序填Button1~3的文案，文案为空的按钮自动隐藏
	// 只填1个=告知框(OK)，填2个=二次确认(Yes/No)，填3个=三选
	public class UIMsgPanelData : UIPanelData
	{
		public string Message;

		public string Button1Text;
		public Action OnButton1;

		public string Button2Text;
		public Action OnButton2;

		public string Button3Text;
		public Action OnButton3;
	}
	public partial class UIMsgPanel : UIPanel
	{
		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIMsgPanelData ?? new UIMsgPanelData();
		}

		protected override void OnOpen(IUIData uiData = null)
		{
			if (uiData is UIMsgPanelData newData) mData = newData; // 面板被复用时刷新数据

			Message.text = mData.Message;

			SetupButton(Button1, mData.Button1Text, mData.OnButton1);
			SetupButton(Button2, mData.Button2Text, mData.OnButton2);
			SetupButton(Button3, mData.Button3Text, mData.OnButton3);

			// 右上角关闭视为"什么都不选"，直接关面板，不触发任何回调
			BackBtn.onClick.RemoveAllListeners();
			BackBtn.onClick.AddListener(CloseSelf);
		}

		// 文案为空的按钮隐藏；点击任意按钮都会先执行回调再关闭面板
		private void SetupButton(Button button, string label, Action onClick)
		{
			bool used = !string.IsNullOrEmpty(label);
			button.gameObject.SetActive(used);
			if (!used) return;

			var text = button.GetComponentInChildren<TMP_Text>();
			if (text != null) text.text = label;

			button.onClick.RemoveAllListeners();
			button.onClick.AddListener(() =>
			{
				onClick?.Invoke();
				CloseSelf();
			});
		}

		protected override void OnShow()
		{
		}

		protected override void OnHide()
		{
		}

		protected override void OnClose()
		{
		}
	}
}
