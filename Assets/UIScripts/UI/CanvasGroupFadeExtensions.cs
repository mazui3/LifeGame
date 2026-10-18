using DG.Tweening;
using UnityEngine;

namespace QFramework.Example
{
	// 面板内容的通用淡入。任何挂了CanvasGroup的物体都能 group.FadeIn(duration) 直接复用，
	// 不用在每个面板里重写一遍alpha=0 + DOFade。放在扩展方法里而不是UIPanel基类里，是因为
	// UIPanel.cs是QFramework本体文件，改了会在升级时被覆盖，也不该让框架基类背上DOTween依赖。
	public static class CanvasGroupFadeExtensions
	{
		/// <summary>
		/// 从alpha 0淡入到1。返回Tween，方便调用方再接 .SetEase()/.OnComplete() 等。
		/// </summary>
		/// <param name="delay">起始延迟，比如要等别的入场动画落位后再淡入</param>
		public static Tween FadeIn(this CanvasGroup group, float duration, float delay = 0f)
		{
			if (group == null) return null;
			group.DOKill();            // 先清掉上一次没播完的，重开面板时不叠加
			group.alpha = 0f;
			return group.DOFade(1f, duration)
						.SetDelay(delay)
						.SetLink(group.gameObject); // 物体销毁时自动kill，免得tween动到已销毁对象
		}
	}
}
