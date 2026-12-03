namespace EtherSharp.Client.Modules.Events;

/// <summary>
/// Internal events module interface, available by casting an events module to it.
/// </summary>
public interface IInternalEventsModule
{
    /// <summary>
    /// The underlying service provider of the EtherClient that created the events module.
    /// </summary>
    public IServiceProvider Provider { get; }
}
