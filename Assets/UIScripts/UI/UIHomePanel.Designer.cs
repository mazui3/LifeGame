using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:50d0ac44-4c1f-4cb5-b2d9-ea9e857994f0
	public partial class UIHomePanel
	{
		public const string Name = "UIHomePanel";
		
		[SerializeField]
		public TMPro.TextMeshProUGUI GoalDisplay;
		[SerializeField]
		public TMPro.TextMeshProUGUI TodaysDate;
		[SerializeField]
		public TMPro.TextMeshProUGUI TodaysYear;
		[SerializeField]
		public UnityEngine.UI.Button GoHome;
		[SerializeField]
		public RectTransform Interactive;
		[SerializeField]
		public UnityEngine.UI.Button CheckSystemData;
		[SerializeField]
		public UnityEngine.UI.Button DesignNextMonth;
		[SerializeField]
		public UnityEngine.UI.Button ViewGoals;
		[SerializeField]
		public UnityEngine.UI.Button GoToNextMonth;
		[SerializeField]
		public TMPro.TextMeshProUGUI Location;
		
		private UIHomePanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			GoalDisplay = null;
			TodaysDate = null;
			TodaysYear = null;
			GoHome = null;
			Interactive = null;
			CheckSystemData = null;
			DesignNextMonth = null;
			ViewGoals = null;
			GoToNextMonth = null;
			Location = null;
			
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
