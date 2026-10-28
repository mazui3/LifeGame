using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:aca65f87-9812-4ca9-9c25-175d0a99a8cb
	public partial class UIEndPanel
	{
		public const string Name = "UIEndPanel";
		
		[SerializeField]
		public UnityEngine.RectTransform End;
		[SerializeField]
		public RectTransform Endroll;
		[SerializeField]
		public TMPro.TextMeshProUGUI PlayerName;
		[SerializeField]
		public TMPro.TextMeshProUGUI Init;
		[SerializeField]
		public TMPro.TextMeshProUGUI Farewell;
		[SerializeField]
		public UnityEngine.UI.Button BackBtn;
		
		private UIEndPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			End = null;
			Endroll = null;
			PlayerName = null;
			Init = null;
			Farewell = null;
			BackBtn = null;
			
			mData = null;
		}
		
		public UIEndPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UIEndPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UIEndPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
