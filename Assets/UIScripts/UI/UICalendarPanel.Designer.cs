using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:7b13fd3c-9c92-4be1-afdb-95408ef4c7aa
	public partial class UICalendarPanel
	{
		public const string Name = "UICalendarPanel";
		
		[SerializeField]
		public RectTransform ScheduleTabHeader;
		[SerializeField]
		public UnityEngine.UI.Button BackBtn;
		
		private UICalendarPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			ScheduleTabHeader = null;
			BackBtn = null;
			
			mData = null;
		}
		
		public UICalendarPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UICalendarPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UICalendarPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
