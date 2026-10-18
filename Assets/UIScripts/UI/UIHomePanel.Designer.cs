using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:551de459-0a92-4dab-990f-c5bc1545a2dd
	public partial class UIHomePanel
	{
		public const string Name = "UIHomePanel";
		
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
		public TMPro.TextMeshProUGUI GoalDisplay;
		[SerializeField]
		public TMPro.TextMeshProUGUI TodaysDate;
		[SerializeField]
		public TMPro.TextMeshProUGUI TodaysYear;
		
		private UIHomePanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			GoHome = null;
			Interactive = null;
			CheckSystemData = null;
			DesignNextMonth = null;
			ViewGoals = null;
			GoToNextMonth = null;
			GoalDisplay = null;
			TodaysDate = null;
			TodaysYear = null;
			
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
