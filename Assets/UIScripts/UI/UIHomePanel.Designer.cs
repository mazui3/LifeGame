using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:5989b801-4ed1-4c24-922e-5a815d231fcb
	public partial class UIHomePanel
	{
		public const string Name = "UIHomePanel";
		
		[SerializeField]
		public UnityEngine.UI.Button CheckSystemData;
		[SerializeField]
		public UnityEngine.UI.Button DesignNextMonth;
		[SerializeField]
		public UnityEngine.UI.Button ViewMissions;
		[SerializeField]
		public TMPro.TextMeshProUGUI TodaysDate;
		[SerializeField]
		public UnityEngine.UI.Button GoToNextMonth;
		
		private UIHomePanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			CheckSystemData = null;
			DesignNextMonth = null;
			ViewMissions = null;
			TodaysDate = null;
			GoToNextMonth = null;
			
			mData = null;
		}
		
		public UIHomePanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UIHomePanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UIHomePanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
