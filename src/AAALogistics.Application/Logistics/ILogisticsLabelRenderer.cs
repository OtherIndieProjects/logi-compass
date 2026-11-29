namespace AAALogistics.Application.Logistics;

public interface ILogisticsLabelRenderer
{
    byte[] Render(string format, string value);
}
