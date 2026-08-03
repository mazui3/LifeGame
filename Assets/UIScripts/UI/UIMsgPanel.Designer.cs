using System;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	// Generate Id:7ab51112-53de-4a06-9649-afd7d7ea471b
	public partial class UIMsgPanel
	{
		public const string Name = "UIMsgPanel";
		
		[SerializeField]
		public TMPro.TextMeshProUGUI Message;
		[SerializeField]
		public UnityEngine.UI.Button BackBtn;
		[SerializeField]
		public UnityEngine.UI.Button Button1;
		[SerializeField]
		public UnityEngine.UI.Button Button2;
		[SerializeField]
		public UnityEngine.UI.Button Button3;
		
		private UIMsgPanelData mPrivateData = null;
		
		protected override void ClearUIComponents()
		{
			Message = null;
			BackBtn = null;
			Button1 = null;
			Button2 = null;
			Button3 = null;
			
			mData = null;
		}
		
		public UIMsgPanelData Data
		{
			get
			{
				return mData;
			}
		}
		
		UIMsgPanelData mData
		{
			get
			{
				return mPrivateData ?? (mPrivateData = new UIMsgPanelData());
			}
			set
			{
				mUIData = value;
				mPrivateData = value;
			}
		}
	}
}
