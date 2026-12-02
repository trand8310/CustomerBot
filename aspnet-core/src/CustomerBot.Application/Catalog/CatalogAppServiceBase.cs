using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Application.Services.Dto;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using CustomerBot.Catalog.Dto;
using Microsoft.EntityFrameworkCore;

namespace CustomerBot.Catalog;

public abstract class CatalogAppServiceBase<TEntity, TDto, TCreate> :
    AsyncCrudAppService<TEntity, TDto, int, CatalogListInput, TCreate, TDto>
    where TEntity : class, IEntity<int>, IMayHaveTenant
    where TDto : IEntityDto<int>
{
    protected CatalogAppServiceBase(IRepository<TEntity> repository) : base(repository) { }

    protected override IQueryable<TEntity> CreateFilteredQuery(CatalogListInput input)
        => Repository.GetAll().Where(row => row.TenantId == AbpSession.TenantId);

    protected override async Task<TEntity> GetEntityByIdAsync(int id)
        => await Repository.GetAll().FirstOrDefaultAsync(row => row.Id == id && row.TenantId == AbpSession.TenantId)
            ?? throw new EntityNotFoundException(typeof(TEntity), id);

    protected override TEntity MapToEntity(TCreate input)
    {
        var entity = base.MapToEntity(input);
        entity.TenantId = AbpSession.TenantId;
        return entity;
    }

    public override async Task DeleteAsync(EntityDto<int> input)
    {
        CheckDeletePermission();
        await Repository.DeleteAsync(await GetEntityByIdAsync(input.Id));
    }
}
