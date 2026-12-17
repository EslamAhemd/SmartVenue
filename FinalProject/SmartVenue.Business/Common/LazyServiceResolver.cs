using Microsoft.Extensions.DependencyInjection;

namespace SmartVenue.Business.Common
{
    public sealed class LazyServiceResolver<T> : Lazy<T> where T : notnull
    {
        public LazyServiceResolver(IServiceProvider serviceProvider)
            : base(() => serviceProvider.GetRequiredService<T>())
        {
        }
    }
}
