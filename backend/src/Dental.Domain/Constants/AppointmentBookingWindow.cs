namespace Dental.Domain.Constants;

public static class AppointmentBookingWindow
{
    public static DateOnly LatestDate(DateOnly today) => today.AddMonths(1);
}
