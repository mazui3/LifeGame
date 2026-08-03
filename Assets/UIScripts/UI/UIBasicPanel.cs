using cfg.Enum;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using QFramework;

namespace QFramework.Example
{
	public class UIBasicPanelData : UIPanelData
	{
	}
	public partial class UIBasicPanel : UIPanel, IController
	{
		public IArchitecture GetArchitecture()
		{
			return Global.Interface;
		}

		// private Transform DialogTransformForReset;
		protected override void OnInit(IUIData uiData = null)
		{
			mData = uiData as UIBasicPanelData ?? new UIBasicPanelData();
			// please add init code here

			// DialogTransformForReset = Dialog.transform;
			
			this.GetModel<DialogModel>().IsDialogVisible.Register(isDialogVisible =>
			{
				if (!isDialogVisible)
				{
					PopupHide(Dialog.transform);
				}
				else
				{
					Dialog.SetActive(true);
				}
			}).UnRegisterWhenGameObjectDestroyed(gameObject);
			
			this.GetModel<DialogModel>().CurrentDialogIndex.Register(dialogIndex => 
			{
				DisplayNextDialog(); 
			}).UnRegisterWhenGameObjectDestroyed(gameObject);
			
			// DialogBtn
			DialogBtn.onClick.RemoveAllListeners();
			DialogBtn.onClick.AddListener(() =>
			{
				LoadNextDialog();
			});
		}
		
		protected override void OnOpen(IUIData uiData = null)
		{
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
		
		private void InitDialog()
		{
			//let model to handle the data change first then fresh ui
			DisplayNextDialog();
		}
		
		//ui change model data - for btn action
		private void LoadNextDialog()
		{
			this.SendCommand(new LoadNextDialogCommand());
		}
		
		// then model data bind ui change
		private void DisplayNextDialog()
		{
		}

		#region dotween part
		
		private float animationTime = 0.3f;
		private float slideDistance = 20f; // 滑动距离
		private Vector3 originalPosition;
		
		
		public void PopupOpen(Transform theTransform)
		{
			var canvasGroup = theTransform.GetComponent<CanvasGroup>();
			canvasGroup.alpha = 1f;
			originalPosition = theTransform.position;
			
			theTransform.position = originalPosition - new Vector3(0, slideDistance, 0);
			theTransform.DOMoveY(originalPosition.y, animationTime)
				.SetEase(Ease.OutSine)
				.From(theTransform.position);
		}
		
		public void PopupHide(Transform theTransform)
		{
			var canvasGroup = theTransform.GetComponent<CanvasGroup>();
			canvasGroup.DOFade(0f, animationTime)
				.SetEase(Ease.OutQuad)
				.OnComplete(() =>
				{
					theTransform.position = originalPosition + new Vector3(0, slideDistance, 0);
					theTransform.gameObject.SetActive(false);
				});
		}
		
		//there should be a better way to do this, right?
		private Vector3 originalPositionAnswer;
		public void PopupOpenAnswer(Transform theTransform)
		{
			var canvasGroup = theTransform.GetComponent<CanvasGroup>();
			canvasGroup.alpha = 1f;
			originalPositionAnswer = theTransform.position;
			
			theTransform.position = originalPositionAnswer - new Vector3(0, slideDistance, 0);
			theTransform.DOMoveY(originalPositionAnswer.y, animationTime)
				.SetEase(Ease.OutSine)
				.From(theTransform.position);
		}
		
		public void PopupHideAnswer(Transform theTransform)
		{
			var canvasGroup = theTransform.GetComponent<CanvasGroup>();
			canvasGroup.DOFade(0f, animationTime)
				.SetEase(Ease.OutQuad)
				.OnComplete(() =>
				{
					theTransform.position = originalPositionAnswer + new Vector3(0, slideDistance, 0);
					theTransform.gameObject.SetActive(false);
				});
		}
		#endregion
	}
}

public class LoadNextDialogCommand : AbstractCommand
{
	public LoadNextDialogCommand()
	{
	}
	protected override void OnExecute()
	{
		this.GetModel<DialogModel>().NextDialog();
	}
}