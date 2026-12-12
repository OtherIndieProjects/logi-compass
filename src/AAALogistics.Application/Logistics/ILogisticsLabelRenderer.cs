namespace AAALogistics.Application.Logistics;

public interface ILogisticsLabelRenderer
{
    byte[] Render(string format, string value, int? width = null, int? height = null, int? dpi = null);
}
