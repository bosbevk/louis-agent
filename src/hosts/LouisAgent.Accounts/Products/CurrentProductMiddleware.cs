using LouisAgent.Abstractions.Tenancy;

namespace LouisAgent.Accounts.Products;

/// <summary>Fills in the request's <see cref="CurrentProduct"/> from its address, before any account route runs.</summary>
public static class CurrentProductMiddleware
{
    /// <summary>Names the product on every request to a listed address; put it before what reads the person.</summary>
    public static IApplicationBuilder UseCurrentProduct(this IApplicationBuilder app, ProductHosts products) =>
        app.Use((context, next) =>
        {
            string? id = products.ProductOf(context.Request.Host.Value);
            if (id is not null)
                context.RequestServices.GetRequiredService<CurrentProduct>().Set(id, products.Products[id]);
            return next(context);
        });
}
