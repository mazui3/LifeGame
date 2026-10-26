using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 提示按钮的用途。加一种=枚举加值 + PromptButton.KindText里加一行
public enum PromptKind
{
    Talk,  // 对话
    Exit,  // 出门
    Enter, // 进入（进建筑）
}

// 通用交互提示按钮：一个Button + 一个label，挂在"Prompt Button"预制体上。
// label文字按用途(PromptKind)显示"对话"/"出门"。由UIPromptPanel生成它时调SetKind决定。
public class PromptButton : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private TMP_Text label;

    // 没在Inspector连button就现取自身上的
    public Button Button => button != null ? button : (button = GetComponent<Button>());

    public void SetKind(PromptKind kind)
    {
        if (label != null) label.text = KindText(kind);
        else Debug.LogWarning($"[PromptButton] {name} 没连label，显示不了用途文字");
    }

    // 用途 -> 按钮上显示的文字（硬编码在这一处）
    private static string KindText(PromptKind kind)
    {
        switch (kind)
        {
            case PromptKind.Talk: return "Talk";
            case PromptKind.Exit: return "GoOut";
            case PromptKind.Enter: return "Enter";
            default: return string.Empty;
        }
    }
}
