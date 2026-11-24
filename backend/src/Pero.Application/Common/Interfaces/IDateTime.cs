namespace Pero.Application.Common.Interfaces;


public interface IDateTime
{
    DateTimeOffset Now { get; }
}