using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Task_Management_API.Data;
using Task_Management_API.Dtos.RecurringTasks;
using Task_Management_API.Enums;
using Task_Management_API.Models;
using Task_Management_API.Services.Interfaces;

namespace Task_Management_API.Services;

public sealed class RecurringTaskService : IRecurringTaskService
{
    private readonly AppDbContext _context;

    public RecurringTaskService(AppDbContext context) => _context = context;

    public async Task<IEnumerable<RecurringTaskResponseDto>> GetAllAsync(int? userId, bool isAdmin)
    {
        var query = _context.RecurringTasks.AsNoTracking();
        if (!isAdmin) query = query.Where(x => x.UserId == userId);
        var items = await query.OrderBy(x => x.Title).ToListAsync();
        return items.Select(ToDto);
    }

    public async Task<RecurringTaskResponseDto?> GetByIdAsync(int id, int? userId, bool isAdmin)
    {
        var item = await _context.RecurringTasks.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return item is null || (!isAdmin && item.UserId != userId) ? null : ToDto(item);
    }

    public async Task<RecurringTaskResponseDto> CreateAsync(CreateRecurringTaskDto dto, int userId)
    {
        var mask = NormalizeDays(dto.DaysOfWeek, dto.DaysOfWeekMask);
        Validate(dto.Frequency, mask);
        var item = new RecurringTask
        {
            Title = dto.Title.Trim(), Description = Clean(dto.Description), Frequency = dto.Frequency,
            DaysOfWeekMask = mask, TimeOfDay = dto.TimeOfDay, IsActive = dto.IsActive,
            CreatedAt = DateTime.UtcNow, UserId = userId
        };
        _context.RecurringTasks.Add(item);
        await _context.SaveChangesAsync();
        return ToDto(item);
    }

    public async Task<RecurringTaskResponseDto?> UpdateAsync(int id, UpdateRecurringTaskDto dto, int? userId, bool isAdmin)
    {
        var mask = NormalizeDays(dto.DaysOfWeek, dto.DaysOfWeekMask);
        Validate(dto.Frequency, mask);
        var item = await _context.RecurringTasks.FirstOrDefaultAsync(x => x.Id == id);
        if (item is null || (!isAdmin && item.UserId != userId)) return null;
        item.Title = dto.Title.Trim(); item.Description = Clean(dto.Description); item.Frequency = dto.Frequency;
        item.DaysOfWeekMask = mask; item.TimeOfDay = dto.TimeOfDay; item.IsActive = dto.IsActive;
        await _context.SaveChangesAsync();
        return ToDto(item);
    }

    public async Task<bool> DeleteAsync(int id, int? userId, bool isAdmin)
    {
        var item = await _context.RecurringTasks.FirstOrDefaultAsync(x => x.Id == id);
        if (item is null || (!isAdmin && item.UserId != userId)) return false;
        _context.RecurringTasks.Remove(item);
        await _context.SaveChangesAsync();
        return true;
    }

    private static void Validate(RecurringTaskFrequency frequency, int mask)
    {
        if (frequency == RecurringTaskFrequency.Weekly && mask == 0)
            throw new ArgumentException("Weekly schedules must include at least one day.");
        if (mask is < 0 or > 127) throw new ArgumentException("DaysOfWeekMask must be between 0 and 127.");
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static RecurringTaskResponseDto ToDto(RecurringTask item) => new()
    {
        Id = item.Id, Title = item.Title, Description = item.Description, Frequency = item.Frequency,
        DaysOfWeekMask = item.DaysOfWeekMask, DaysOfWeek = GetDays(item.DaysOfWeekMask), TimeOfDay = item.TimeOfDay, IsActive = item.IsActive,
        CreatedAt = item.CreatedAt, NextOccurrence = GetNext(item), ScheduleLabel = GetLabel(item)
    };

    private static List<string> GetDays(int mask) =>
        new[] { "الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت" }
            .Where((_, index) => (mask & (1 << index)) != 0).ToList();

    private static int NormalizeDays(List<string>? days, int mask)
    {
        if (days is null || days.Count == 0) return mask;
        var aliases = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["الأحد"] = 1, ["الاحد"] = 1, ["sunday"] = 1,
            ["الاثنين"] = 2, ["الإثنين"] = 2, ["monday"] = 2,
            ["الثلاثاء"] = 4, ["tuesday"] = 4,
            ["الأربعاء"] = 8, ["الاربعاء"] = 8, ["wednesday"] = 8,
            ["الخميس"] = 16, ["thursday"] = 16,
            ["الجمعة"] = 32, ["friday"] = 32,
            ["السبت"] = 64, ["saturday"] = 64
        };
        var result = 0;
        foreach (var day in days)
        {
            var key = day.Trim();
            if (!aliases.TryGetValue(key, out var bit)) throw new ArgumentException($"اسم اليوم غير معروف: {day}");
            result |= bit;
        }
        return result;
    }

    private static string GetLabel(RecurringTask item)
    {
        if (item.Frequency == RecurringTaskFrequency.Daily) return "كل يوم";
        var names = new[] { "الأحد", "الاثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت" };
        var selected = Enumerable.Range(0, 7).Where(day => (item.DaysOfWeekMask & (1 << day)) != 0).Select(day => names[day]);
        return string.Join("، ", selected);
    }

    private static DateTimeOffset? GetNext(RecurringTask item)
    {
        if (!item.IsActive) return null;
        var now = DateTimeOffset.Now;
        for (var i = 0; i <= 7; i++)
        {
            var date = now.Date.AddDays(i);
            var day = (int)date.DayOfWeek;
            if (item.Frequency == RecurringTaskFrequency.Weekly && (item.DaysOfWeekMask & (1 << day)) == 0) continue;
            var candidate = new DateTimeOffset(date, now.Offset);
            if (item.TimeOfDay is { } time) candidate = candidate.Add(time);
            if (candidate > now) return candidate;
        }
        return null;
    }
}
