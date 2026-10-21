using System;
using System.Collections;
using System.Collections.Generic;
using cfg.Data;
using QFramework;
using QFramework.Example;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CalendarGridView : MonoBehaviour, IController
{
    public IArchitecture GetArchitecture() => Global.Interface;

    [SerializeField] private CalendarCell cellPrefab;
    [SerializeField] private RectTransform gridRoot; // 挂 GridLayoutGroup
    [SerializeField] private TMP_Text[] weekdayHeaders;
    
    private const int Rows = 6;
    private const int Cols = 7;
    private const int PoolSize = Rows * Cols; // 42
    private const int FifthRowEndIndex = 35;  // 前5行 = 35格 (index 0~34)
    
    private readonly List<CalendarCell> _cellPool = new List<CalendarCell>();
    private GridLayoutGroup _gridLayoutGroup;
    
    private void Awake()
    {
        _gridLayoutGroup = gridRoot.GetComponent<GridLayoutGroup>();
    
        for (int i = 0; i < PoolSize; i++)
        {
            var cell = Instantiate(cellPrefab, gridRoot);
            cell.OnScheduleDropped += HandleScheduleDropped; // 订阅一次，Cell复用42次不用重复订阅
            cell.OnScheduleRemoved += instanceId => OnScheduleRemoved?.Invoke(instanceId);
            _cellPool.Add(cell);
        }
    }
    // 自己也不发Command，继续往上抛，交给真正的Controller
    public event Action<int, int, int, int> OnScheduleDropped;
    public event Action<int> OnScheduleRemoved; // 双击删除某条日程，参数是instanceId
    
    private void HandleScheduleDropped(int year, int month, int day, int scheduleConfigId)
    {
        OnScheduleDropped?.Invoke(year, month, day, scheduleConfigId);
    }
    
    public void Render(int year, int month, IReadOnlyDictionary<int, List<ScheduleInstance>> monthlySchedule)
    {
        int daysInMonth = DateTime.DaysInMonth(year, month);
        var firstDate = new DateTime(year, month, 1);
        int firstWeekdayOffset = (int)firstDate.DayOfWeek; // 周日=0；周一开头见上条回复注释
    
        int totalCellsNeeded = firstWeekdayOffset + daysInMonth;
        bool needsSixthRow = totalCellsNeeded > FifthRowEndIndex;
    
        int prevMonthDays = DateTime.DaysInMonth(
            month == 1 ? year - 1 : year,
            month == 1 ? 12 : month - 1);
    
        int activeCellCount = needsSixthRow ? PoolSize : FifthRowEndIndex;
    
        for (int i = 0; i < PoolSize; i++)
        {
            bool shouldBeActive = i < activeCellCount;
            _cellPool[i].gameObject.SetActive(shouldBeActive);
    
            if (!shouldBeActive) continue; // 第6行不需要时，直接跳过Bind，省点性能
    
            int dayOffset = i - firstWeekdayOffset;
    
            if (dayOffset < 0)
            {
                int prevDay = prevMonthDays + dayOffset + 1;
                _cellPool[i].BindPadding(prevDay, isNextMonth: false);
            }
            else if (dayOffset >= daysInMonth)
            {
                int nextDay = dayOffset - daysInMonth + 1;
                _cellPool[i].BindPadding(nextDay, isNextMonth: true);
            }
            else
            {
                int day = dayOffset + 1;
                monthlySchedule.TryGetValue(day, out var schedules);
                bool isHoliday = this.GetSystem<ScheduleSystem>().IsHoliday(year, month, day);
                _cellPool[i].Bind(year, month, day, isHoliday, schedules);
            }
        }
    
        // 强制GridLayoutGroup重新计算，SetActive在同一帧内有时不会立刻触发重排
        LayoutRebuilder.ForceRebuildLayoutImmediate(gridRoot);
    }
}
