using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:080fd39c-42d5-4ff6-b5b1-e5cf1580e177
	public partial class UIToastPanel
	{
		public const string Name = "UIToastPanel";
		
		[SerializeField]
		public TMPro.TextMeshProUGUI Message;
		
		private UIToastPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			Message = null;
			
			mData = null;
		}
		
		public UIToastPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UIToastPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UIToastPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
