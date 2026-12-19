using AAALogistics.Domain.Security;

namespace AAALogistics.Domain.Tests;

public sealed class RangoPermissionCatalogTests
{
    [Fact]
    public void Cliente_Is_Exclusive_From_Internal_Assignable()
    {
        Assert.False(AppRoles.IsInternal(AppRoles.Customer));
        Assert.True(AppRoles.IsCustomer(AppRoles.Customer));
        Assert.Contains(AppRoles.Gerente, AppRoles.InternalAssignable);
        Assert.Contains(AppRoles.Compras, AppRoles.InternalAssignable);
        Assert.Contains(AppRoles.Almacen, AppRoles.InternalAssignable);
        Assert.DoesNotContain(AppRoles.Customer, AppRoles.InternalAssignable);
        Assert.DoesNotContain(AppRoles.AsistenteLogistica, AppRoles.InternalAssignable);
        Assert.DoesNotContain(AppRoles.Worker, AppRoles.All);
        Assert.Contains(AppRoles.Operario, AppRoles.InternalAssignable);
        Assert.Contains(AppRoles.Encargado, AppRoles.InternalAssignable);
        Assert.Contains(AppRoles.Coordinador, AppRoles.InternalAssignable);
        Assert.Contains(AppRoles.Administrativo, AppRoles.InternalAssignable);
        Assert.Contains(AppRoles.Administrativo, AppRoles.All);
        Assert.DoesNotContain(AppRoles.Administrativo, AppRoles.LegacyInternal);
        Assert.DoesNotContain(AppRoles.OperarioLogistica, AppRoles.InternalAssignable);
    }

    [Theory]
    [InlineData(AppRoles.Gerente)]
    [InlineData(AppRoles.Compras)]
    [InlineData(AppRoles.Ventas)]
    [InlineData(AppRoles.Almacen)]
    [InlineData(AppRoles.Finanzas)]
    [InlineData(AppRoles.Calidad)]
    [InlineData(AppRoles.Admin)]
    [InlineData(AppRoles.Worker)]
    public void Sap_And_Legacy_Internal_Ranges_Are_Internal(string role) =>
        Assert.True(AppRoles.IsInternal(role));

    [Fact]
    public void Union_Of_Ventas_And_Almacen_Includes_Both_Sets()
    {
        var permissions = RangoPermissionCatalog.UnionForRoles(
            [AppRoles.Ventas, AppRoles.Almacen]);

        Assert.Contains(AppPermissions.InvoiceIssue, permissions);
        Assert.Contains(AppPermissions.SalesOrderPrepare, permissions);
        Assert.Contains(AppPermissions.WarehouseManage, permissions);
        Assert.DoesNotContain(AppPermissions.PurchaseOrderCreate, permissions);
    }

    [Fact]
    public void Gerente_Has_Internal_Broad_Except_CreateOwn_And_Terminate()
    {
        var permissions = RangoPermissionCatalog.ForRole(AppRoles.Gerente);
        Assert.Contains(AppPermissions.InvoiceConfig, permissions);
        Assert.Contains(AppPermissions.UserManageRanges, permissions);
        Assert.DoesNotContain(AppPermissions.SalesOrderCreateOwn, permissions);
        Assert.DoesNotContain(AppPermissions.UserTerminate, permissions);
    }

    [Fact]
    public void Almacen_Has_Wh_Loc_Stock_Not_Purchases_Or_Sales_Mutators()
    {
        var permissions = RangoPermissionCatalog.ForRole(AppRoles.Almacen);
        Assert.Contains(AppPermissions.LocationManage, permissions);
        Assert.Contains(AppPermissions.WarehouseManage, permissions);
        Assert.Contains(AppPermissions.StockAdjust, permissions);
        Assert.Contains(AppPermissions.CmrManage, permissions);
        Assert.Contains(AppPermissions.SalesOrderPrepare, permissions);
        Assert.Contains(AppPermissions.SalesOrderRead, permissions);
        Assert.DoesNotContain(AppPermissions.PurchaseOrderCreate, permissions);
        Assert.DoesNotContain(AppPermissions.SalesOrderCreate, permissions);
        Assert.DoesNotContain(AppPermissions.InvoiceIssue, permissions);
    }

    [Fact]
    public void Compras_Has_Po_And_Gr_Not_Sales()
    {
        var permissions = RangoPermissionCatalog.ForRole(AppRoles.Compras);
        Assert.Contains(AppPermissions.PurchaseOrderCreate, permissions);
        Assert.Contains(AppPermissions.GoodsReceiptPost, permissions);
        Assert.Contains(AppPermissions.SupplierManage, permissions);
        Assert.DoesNotContain(AppPermissions.SalesOrderCreate, permissions);
        Assert.DoesNotContain(AppPermissions.LocationManage, permissions);
    }

    [Fact]
    public void Finanzas_Has_Invoice_Config_And_Audit_Not_Stock_Mutators()
    {
        var permissions = RangoPermissionCatalog.ForRole(AppRoles.Finanzas);
        Assert.Contains(AppPermissions.InvoiceConfig, permissions);
        Assert.Contains(AppPermissions.InvoiceIssue, permissions);
        Assert.Contains(AppPermissions.StockRead, permissions);
        Assert.Contains(AppPermissions.AuditVerify, permissions);
        Assert.DoesNotContain(AppPermissions.StockAdjust, permissions);
        Assert.DoesNotContain(AppPermissions.BackupManage, permissions);
    }

    [Fact]
    public void Calidad_Has_Qm_Stock_Adjust_And_Audit_Not_Transfer()
    {
        var permissions = RangoPermissionCatalog.ForRole(AppRoles.Calidad);
        Assert.Contains(AppPermissions.MaterialManage, permissions);
        Assert.Contains(AppPermissions.StockAdjust, permissions);
        Assert.Contains(AppPermissions.AuditVerify, permissions);
        Assert.DoesNotContain(AppPermissions.StockTransfer, permissions);
        Assert.DoesNotContain(AppPermissions.PurchaseOrderCreate, permissions);
        Assert.DoesNotContain(AppPermissions.BackupManage, permissions);
    }

    [Fact]
    public void Almacen_And_Compras_Do_Not_Have_Audit_Verify()
    {
        Assert.DoesNotContain(
            AppPermissions.AuditVerify,
            RangoPermissionCatalog.ForRole(AppRoles.Almacen));
        Assert.DoesNotContain(
            AppPermissions.AuditVerify,
            RangoPermissionCatalog.ForRole(AppRoles.Compras));
        Assert.DoesNotContain(
            AppPermissions.AuditVerify,
            RangoPermissionCatalog.ForRole(AppRoles.Ventas));
        Assert.DoesNotContain(
            AppPermissions.AuditVerify,
            RangoPermissionCatalog.ForRole(AppRoles.Customer));
    }

    [Fact]
    public void Ventas_Has_Create_Prep_Invoice_Not_Warehouse()
    {
        var permissions = RangoPermissionCatalog.ForRole(AppRoles.Ventas);
        Assert.Contains(AppPermissions.SalesOrderCreate, permissions);
        Assert.Contains(AppPermissions.SalesOrderPrepare, permissions);
        Assert.Contains(AppPermissions.InvoiceIssue, permissions);
        Assert.Contains(AppPermissions.ReturnManage, permissions);
        Assert.DoesNotContain(AppPermissions.WarehouseManage, permissions);
        Assert.DoesNotContain(AppPermissions.StockAdjust, permissions);
    }

    [Fact]
    public void Admin_And_Gerente_Have_Return_Manage()
    {
        Assert.Contains(
            AppPermissions.ReturnManage,
            RangoPermissionCatalog.ForRole(AppRoles.Admin));
        Assert.Contains(
            AppPermissions.ReturnManage,
            RangoPermissionCatalog.ForRole(AppRoles.Gerente));
    }

    [Fact]
    public void Operario_Posts_Receipts_And_Does_Not_Adjust_Or_Manage_Masters()
    {
        var permissions = RangoPermissionCatalog.ForRole(AppRoles.Operario);
        Assert.Contains(AppPermissions.GoodsReceiptPost, permissions);
        Assert.Contains(AppPermissions.SalesOrderPrepare, permissions);
        Assert.DoesNotContain(AppPermissions.StockAdjust, permissions);
        Assert.DoesNotContain(AppPermissions.DeliveryPost, permissions);
        Assert.DoesNotContain(AppPermissions.MaterialManage, permissions);
        Assert.DoesNotContain(AppPermissions.UserManagePermissions, permissions);
        Assert.DoesNotContain(AppPermissions.ProductionComplete, permissions);
    }

    [Fact]
    public void Encargado_Adds_Floor_Exceptions_Without_Opening_Or_Approvals()
    {
        var permissions = RangoPermissionCatalog.ForRole(AppRoles.Encargado);
        Assert.Contains(AppPermissions.StockAdjust, permissions);
        Assert.Contains(AppPermissions.ProductionComplete, permissions);
        Assert.Contains(AppPermissions.PrepForceLeave, permissions);
        Assert.Contains(AppPermissions.ReturnManage, permissions);
        Assert.DoesNotContain(AppPermissions.ApprovalDecide, permissions);
        Assert.DoesNotContain(AppPermissions.CarrierManage, permissions);
        Assert.DoesNotContain(AppPermissions.PurchaseOrderCreate, permissions);
    }

    [Fact]
    public void Coordinador_Decides_Approvals_Without_Creating_Purchase_Orders()
    {
        var permissions = RangoPermissionCatalog.ForRole(AppRoles.Coordinador);
        Assert.Contains(AppPermissions.ApprovalDecide, permissions);
        Assert.Contains(AppPermissions.WarehouseDepartment, permissions);
        Assert.Contains(AppPermissions.ReportRead, permissions);
        Assert.Contains(AppPermissions.CarrierManage, permissions);
        Assert.DoesNotContain(AppPermissions.PurchaseOrderCreate, permissions);
        Assert.DoesNotContain(AppPermissions.UserManagePermissions, permissions);
        Assert.DoesNotContain(AppPermissions.MaterialManage, permissions);
    }

    [Fact]
    public void New_Floor_Roles_Map_To_Themselves()
    {
        Assert.Equal([AppRoles.Operario], AppRoles.MapLegacyToSap(AppRoles.Operario));
        Assert.Equal([AppRoles.Encargado], AppRoles.MapLegacyToSap(AppRoles.Encargado));
        Assert.Equal([AppRoles.Coordinador], AppRoles.MapLegacyToSap(AppRoles.Coordinador));
        Assert.Equal([AppRoles.Almacen], AppRoles.MapLegacyToSap(AppRoles.OperarioLogistica));
        Assert.Equal([AppRoles.Administrativo], AppRoles.MapLegacyToSap(AppRoles.Administrativo));
    }

    [Fact]
    public void Administrativo_Runs_The_Office_And_Does_Not_Inherit_Warehouse_Masters()
    {
        var permissions = RangoPermissionCatalog.ForRole(AppRoles.Administrativo);
        Assert.Contains(AppPermissions.GoodsReceiptPost, permissions);
        Assert.Contains(AppPermissions.DeliveryPost, permissions);
        Assert.Contains(AppPermissions.DeliveryNoteManage, permissions);
        Assert.Contains(AppPermissions.CmrManage, permissions);
        Assert.Contains(AppPermissions.CarrierManage, permissions);
        Assert.Contains(AppPermissions.SalesOrderClose, permissions);
        Assert.Contains(AppPermissions.InvoicePrint, permissions);
        Assert.DoesNotContain(AppPermissions.MaterialManage, permissions);
        Assert.DoesNotContain(AppPermissions.WarehouseManage, permissions);
        Assert.DoesNotContain(AppPermissions.LocationManage, permissions);
        Assert.DoesNotContain(AppPermissions.StockOpeningImport, permissions);
        Assert.DoesNotContain(AppPermissions.StockAdjust, permissions);
        Assert.DoesNotContain(AppPermissions.InvoiceIssue, permissions);
        Assert.DoesNotContain(AppPermissions.InvoiceRectify, permissions);
        Assert.DoesNotContain(AppPermissions.PurchaseOrderCreate, permissions);
        Assert.DoesNotContain(AppPermissions.ProductionComplete, permissions);
        Assert.DoesNotContain(AppPermissions.ApprovalDecide, permissions);
        Assert.False(AppRoles.IsLegacy(AppRoles.Administrativo));
    }

    [Fact]
    public void Legacy_Coordinador_Maps_To_Almacen_And_Compras()
    {
        var mapped = AppRoles.MapLegacyToSap(AppRoles.CoordinadorLogistica);
        Assert.Equal(
            [AppRoles.Almacen, AppRoles.Compras],
            mapped.Order(StringComparer.Ordinal).ToArray());
    }
}
