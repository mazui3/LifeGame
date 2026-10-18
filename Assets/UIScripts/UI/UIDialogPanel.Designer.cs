using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:fd63f962-a7bc-420e-a0f9-6576e6ef3ec8
	public partial class UIDialogPanel
	{
		public const string Name = "UIDialogPanel";
		
		[SerializeField]
		public UnityEngine.UI.Image Background;
		[SerializeField]
		public TMPro.TextMeshProUGUI DialogText;
		[SerializeField]
		public UnityEngine.RectTransform CompleteSign;
		[SerializeField]
		public UnityEngine.UI.Image Emoji;
		[SerializeField]
		public UnityEngine.UI.Image TailRight;
		[SerializeField]
		public UnityEngine.UI.Image TailLeft;
		[SerializeField]
		public UnityEngine.UI.Button NextButton;
		
		private UIDialogPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			Background = null;
			DialogText = null;
			CompleteSign = null;
			Emoji = null;
			TailRight = null;
			TailLeft = null;
			NextButton = null;
			
			mData = null;
		}
		
		public UIDialogPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UIDialogPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UIDialogPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
