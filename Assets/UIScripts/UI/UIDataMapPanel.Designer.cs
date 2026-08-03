using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:e556d827-21e9-4d2c-8f87-3cd7c0927602
	public partial class UIDataMapPanel
	{
		public const string Name = "UIDataMapPanel";
		
		[SerializeField]
		public UnityEngine.UI.Button BackBtn;
		[SerializeField]
		public UnityEngine.UI.Image DataLists;
		[SerializeField]
		public SystemDataGridView DataGrid;
		[SerializeField]
		public TMPro.TextMeshProUGUI DataInfoText;
		
		private UIDataMapPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			BackBtn = null;
			DataLists = null;
			DataGrid = null;
			DataInfoText = null;
			
			mData = null;
		}
		
		public UIDataMapPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UIDataMapPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UIDataMapPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
