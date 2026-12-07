using System.Security.Claims;
using Microservice.Orders.Data;
using Microservice.Orders.Models;
using Microservice.Orders.Payments;
using Microservice.Orders.Sagas;
using Microsoft.EntityFrameworkCore;

namespace Microservice.Orders.Endpoints;

public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        // Every route is limited to the signed-in user's own orders.
        var group = app.MapGroup("/api/orders")
            .RequireAuthorization();

        group.MapPost("/", async Task<IResult> (
            HttpContext http, CheckoutRequest? request, CheckoutSaga saga, IPaymentStrategyFactory payments,
            ClaimsPrincipal user, CancellationToken cancellationToken) =>
        {
            var payment = payments.Create(request?.PaymentMethod ?? string.Empty);
            if (payment is null)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["paymentMethod"] = ["Choose a supported payment method."]
                });
            }

            var authorization = http.Request.Headers.Authorization.ToString();
            var email = user.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
            var result = await saga.PlaceOrderAsync(CurrentUser.Id(user), email, authorization, payment, cancellationToken);

            if (result.Succeeded)
            {
                return Results.Created($"/api/orders/{result.Order!.Id}", result.Order);
            }

            return Results.Conflict(new { message = result.Error });
        });

        group.MapGet("/{id:guid}", async Task<IResult> (Guid id, ClaimsPrincipal user, OrdersDb db, CancellationToken cancellationToken) =>
        {
            var userId = CurrentUser.Id(user);
            var order = await db.Orders.AsNoTracking()
                .Include(o => o.Lines)
                .FirstOrDefaultAsync(o => o.Id == id && o.UserId == userId, cancellationToken);

            return order is null ? Results.NotFound() : Results.Ok(OrderResponse.From(order));
        });

        // SelectMany flattens each order's lines into one list of purchased items, instead of one entry per order.
        group.MapGet("/items", async (ClaimsPrincipal user, OrdersDb db, CancellationToken cancellationToken) =>
        {
            var userId = CurrentUser.Id(user);

            var items = await db.Orders.AsNoTracking()
                .Where(o => o.UserId == userId && o.Status == OrderStatus.Placed)
                .OrderByDescending(o => o.CreatedAtUtc)
                .SelectMany(o => o.Lines, (o, l) => new PurchasedItemResponse(
                    o.Id, o.CreatedAtUtc, l.ProductId, l.ProductName, l.UnitPrice, l.Quantity))
                .ToListAsync(cancellationToken);

            return Results.Ok(items);
        });

        group.MapGet("/", async (ClaimsPrincipal user, OrdersDb db, CancellationToken cancellationToken) =>
        {
            var userId = CurrentUser.Id(user);

            // Select projects only the columns the response needs. Nothing is tracked, and no full Order entity is built.
            var rows = await db.Orders.AsNoTracking()
                .Where(o => o.UserId == userId)
                .OrderByDescending(o => o.CreatedAtUtc)
                .Select(o => new OrderListRow(
                    o.Id,
                    o.Status,
                    o.Total,
                    o.PaymentMethod,
                    o.FailureReason,
                    o.CreatedAtUtc,
                    // Nested Select: each order's lines are projected in the same query. No Include is needed.
                    o.Lines.Select(l => new OrderLineResponse(l.ProductId, l.ProductName, l.UnitPrice, l.Quantity)).ToList()))
                .ToListAsync(cancellationToken);

            // Enum-to-string happens in memory, after the query, because the translator cannot always convert it.
            return Results.Ok(rows.Select(r => new OrderResponse(
                r.Id, r.Status.ToString(), r.Total, r.PaymentMethod, r.FailureReason, r.CreatedAtUtc, r.Lines)));
        });

        return app;
    }

    // Shape returned by the list query. Status stays an enum until the response is built.
    private sealed record OrderListRow(
        Guid Id,
        OrderStatus Status,
        decimal Total,
        string? PaymentMethod,
        string? FailureReason,
        DateTime CreatedAtUtc,
        List<OrderLineResponse> Lines);
}

public static class CurrentUser
{
    // The identity service puts the user id in the "sub" claim, which ASP.NET maps to NameIdentifier.
    public static Guid Id(ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("Token has no subject claim."));
}
