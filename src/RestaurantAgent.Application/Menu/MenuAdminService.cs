using FluentValidation;
using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Domain.Entities;

namespace RestaurantAgent.Application.Menu;

/// <summary>Admin CRUD for the current tenant's menu. Deletes are soft (IsActive = false); inactive rows count as not found.</summary>
public sealed class MenuAdminService(
    IAppDbContext db,
    IClock clock,
    IValidator<CategoryRequest> categoryValidator,
    IValidator<ProductRequest> productValidator,
    IValidator<OptionGroupRequest> groupValidator,
    IValidator<OptionRequest> optionValidator)
{
    // ---- Categories ----

    public async Task<IReadOnlyList<CategoryDto>> ListCategoriesAsync(CancellationToken ct) =>
        (await db.Categories.Where(c => c.IsActive).OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(ct))
        .Select(c => c.ToDto()).ToList();

    public async Task<CategoryDto> CreateCategoryAsync(CategoryRequest request, CancellationToken ct)
    {
        await categoryValidator.ValidateOrThrowAsync(request, ct);
        var category = new Category { Name = request.Name.Trim(), SortOrder = request.SortOrder };
        db.Categories.Add(category);
        await db.SaveChangesAsync(ct);
        return category.ToDto();
    }

    public async Task<CategoryDto> UpdateCategoryAsync(Guid id, CategoryRequest request, CancellationToken ct)
    {
        await categoryValidator.ValidateOrThrowAsync(request, ct);
        var category = await FindCategoryAsync(id, ct);
        category.Name = request.Name.Trim();
        category.SortOrder = request.SortOrder;
        await db.SaveChangesAsync(ct);
        return category.ToDto();
    }

    public async Task DeleteCategoryAsync(Guid id, CancellationToken ct)
    {
        var category = await FindCategoryAsync(id, ct);
        category.IsActive = false;
        await db.SaveChangesAsync(ct);
    }

    // ---- Products ----

    public async Task<IReadOnlyList<ProductDto>> ListProductsAsync(CancellationToken ct) =>
        (await ProductsWithOptions().Where(p => p.IsActive).OrderBy(p => p.SortOrder).ThenBy(p => p.Name).ToListAsync(ct))
        .Select(p => p.ToDto()).ToList();

    public async Task<ProductDto> GetProductAsync(Guid id, CancellationToken ct) =>
        (await FindProductAsync(id, ct)).ToDto();

    public async Task<ProductDto> CreateProductAsync(ProductRequest request, CancellationToken ct)
    {
        await productValidator.ValidateOrThrowAsync(request, ct);
        await EnsureCategoryExistsAsync(request.CategoryId, ct);
        var product = new Product();
        Apply(product, request);
        product.CreatedAt = product.UpdatedAt = clock.UtcNow;
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        return product.ToDto();
    }

    public async Task<ProductDto> UpdateProductAsync(Guid id, ProductRequest request, CancellationToken ct)
    {
        var product = await FindProductAsync(id, ct);
        await productValidator.ValidateOrThrowAsync(request, ct);
        await EnsureCategoryExistsAsync(request.CategoryId, ct);
        Apply(product, request);
        product.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return product.ToDto();
    }

    public async Task DeleteProductAsync(Guid id, CancellationToken ct)
    {
        var product = await FindProductAsync(id, ct);
        product.IsActive = false;
        product.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    // ---- Option groups ----

    public async Task<OptionGroupDto> CreateOptionGroupAsync(Guid productId, OptionGroupRequest request, CancellationToken ct)
    {
        var product = await FindProductAsync(productId, ct);
        await groupValidator.ValidateOrThrowAsync(request, ct);
        var group = new OptionGroup { ProductId = product.Id };
        Apply(group, request);
        db.OptionGroups.Add(group);
        await db.SaveChangesAsync(ct);
        return group.ToDto();
    }

    public async Task<OptionGroupDto> UpdateOptionGroupAsync(Guid id, OptionGroupRequest request, CancellationToken ct)
    {
        var group = await FindGroupAsync(id, ct);
        await groupValidator.ValidateOrThrowAsync(request, ct);
        Apply(group, request);
        await db.SaveChangesAsync(ct);
        return group.ToDto();
    }

    public async Task DeleteOptionGroupAsync(Guid id, CancellationToken ct)
    {
        var group = await FindGroupAsync(id, ct);
        group.IsActive = false;
        await db.SaveChangesAsync(ct);
    }

    // ---- Options ----

    public async Task<OptionDto> CreateOptionAsync(Guid groupId, OptionRequest request, CancellationToken ct)
    {
        var group = await FindGroupAsync(groupId, ct);
        await optionValidator.ValidateOrThrowAsync(request, ct);
        var option = new Option { OptionGroupId = group.Id };
        Apply(option, request);
        db.Options.Add(option);
        await db.SaveChangesAsync(ct);
        return option.ToDto();
    }

    public async Task<OptionDto> UpdateOptionAsync(Guid id, OptionRequest request, CancellationToken ct)
    {
        var option = await FindOptionAsync(id, ct);
        await optionValidator.ValidateOrThrowAsync(request, ct);
        Apply(option, request);
        await db.SaveChangesAsync(ct);
        return option.ToDto();
    }

    public async Task DeleteOptionAsync(Guid id, CancellationToken ct)
    {
        var option = await FindOptionAsync(id, ct);
        option.IsActive = false;
        await db.SaveChangesAsync(ct);
    }

    // ---- helpers ----

    private IQueryable<Product> ProductsWithOptions() =>
        db.Products.Include(p => p.OptionGroups).ThenInclude(g => g.Options);

    private static void Apply(Product p, ProductRequest r)
    {
        p.CategoryId = r.CategoryId;
        p.Name = r.Name.Trim();
        p.Description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
        p.BasePrice = r.BasePrice;
        p.IsAvailable = r.IsAvailable;
        p.SortOrder = r.SortOrder;
    }

    private static void Apply(OptionGroup g, OptionGroupRequest r)
    {
        g.Name = r.Name.Trim();
        g.IsRequired = r.IsRequired;
        g.MinSelect = r.MinSelect;
        g.MaxSelect = r.MaxSelect;
        g.SortOrder = r.SortOrder;
    }

    private static void Apply(Option o, OptionRequest r)
    {
        o.Name = r.Name.Trim();
        o.PriceDelta = r.PriceDelta;
        o.IsAvailable = r.IsAvailable;
        o.SortOrder = r.SortOrder;
    }

    private async Task EnsureCategoryExistsAsync(Guid categoryId, CancellationToken ct)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == categoryId && c.IsActive, ct))
            throw new AppException(ErrorCodes.Validation, "Kategori bulunamadı.");
    }

    private async Task<Category> FindCategoryAsync(Guid id, CancellationToken ct) =>
        await db.Categories.FirstOrDefaultAsync(c => c.Id == id && c.IsActive, ct)
        ?? throw NotFound("Kategori");

    private async Task<Product> FindProductAsync(Guid id, CancellationToken ct) =>
        await ProductsWithOptions().FirstOrDefaultAsync(p => p.Id == id && p.IsActive, ct)
        ?? throw NotFound("Ürün");

    private async Task<OptionGroup> FindGroupAsync(Guid id, CancellationToken ct) =>
        await db.OptionGroups.Include(g => g.Options).FirstOrDefaultAsync(g => g.Id == id && g.IsActive, ct)
        ?? throw NotFound("Seçenek grubu");

    private async Task<Option> FindOptionAsync(Guid id, CancellationToken ct) =>
        await db.Options.FirstOrDefaultAsync(o => o.Id == id && o.IsActive, ct)
        ?? throw NotFound("Seçenek");

    private static AppException NotFound(string what) => new(ErrorCodes.NotFound, $"{what} bulunamadı.", 404);
}
