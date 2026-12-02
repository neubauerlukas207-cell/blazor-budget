using Budget.Core.Model;

namespace Budget.Core;

/// <summary>Výpočet termínů opakovaných plateb.</summary>
public static class Recurrence
{
    /// <summary>
    /// N-tý termín (0 = první). Počítá se vždy od začátku, ne od předchozího termínu:
    /// platba 31. ledna připadne na 29. února a v březnu zase na 31., nesklouzne na 29.
    /// </summary>
    public static DateOnly Nth(RecurringPayment payment, int n)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        var interval = Math.Max(1, payment.Interval);
        var start = payment.Start;
        return payment.Frequency switch
        {
            Frequency.Weekly => start.AddDays(7 * interval * n),
            Frequency.Monthly => AddMonthsClamped(start, interval * n),
            Frequency.Yearly => AddMonthsClamped(start, 12 * interval * n),
            _ => throw new ArgumentOutOfRangeException(nameof(payment), payment.Frequency, "neznámá frekvence"),
        };
    }

    /// <summary>Přičte měsíce a den ořízne na konec měsíce, pokud v něm neexistuje.</summary>
    public static DateOnly AddMonthsClamped(DateOnly date, int months)
    {
        var target = YearMonth.From(date).AddMonths(months);
        return new DateOnly(target.Year, target.Month, Math.Min(date.Day, target.DaysInMonth));
    }

    /// <summary>Všechny termíny v intervalu [from, to] včetně, s ohledem na začátek a konec platby.</summary>
    public static IEnumerable<DateOnly> Between(RecurringPayment payment, DateOnly from, DateOnly to)
    {
        if (payment.End is { } end && end < to)
        {
            to = end;
        }

        if (to < from || to < payment.Start)
        {
            yield break;
        }

        // přeskočí rovnou k prvnímu termínu poblíž `from` místo procházení od začátku
        var n = EstimateIndex(payment, from);
        while (n > 0 && Nth(payment, n - 1) >= from)
        {
            n--;
        }

        for (; ; n++)
        {
            var date = Nth(payment, n);
            if (date > to)
            {
                yield break;
            }

            if (date >= from)
            {
                yield return date;
            }
        }
    }

    /// <summary>První termín v den <paramref name="after"/> nebo později, případně null, když platba skončila.</summary>
    public static DateOnly? NextOnOrAfter(RecurringPayment payment, DateOnly after)
    {
        var horizon = after.AddYears(Math.Max(1, payment.Interval) + 1);
        foreach (var date in Between(payment, after, horizon))
        {
            return date;
        }

        return null;
    }

    private static int EstimateIndex(RecurringPayment payment, DateOnly from)
    {
        if (from <= payment.Start)
        {
            return 0;
        }

        var interval = Math.Max(1, payment.Interval);
        var months = ((from.Year - payment.Start.Year) * 12) + from.Month - payment.Start.Month;
        var estimate = payment.Frequency switch
        {
            Frequency.Weekly => (from.DayNumber - payment.Start.DayNumber) / (7 * interval),
            Frequency.Monthly => months / interval,
            _ => months / (12 * interval),
        };
        return Math.Max(0, estimate - 1);
    }
}
