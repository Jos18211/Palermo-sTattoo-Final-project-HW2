using PalermoAgenda.Infraestructure.Data;
using PalermoAgenda.Infraestructure.Models;
using PalermoAgenda.Infraestructure.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PalermoAgenda.Infraestructure.Repository.Implementations
{
    public class RepositoryFactura : IRepositoryFactura
    {
        private readonly PalermosTattooContext _context;
        public RepositoryFactura(PalermosTattooContext context)
        {
            _context = context;
        }
        public async Task<int> AddAsync(Factura entity)
        {
            // 1. Descontar stock de cada producto del detalle
            foreach (var detalle in entity.FacturaDetalle.Where(d => d.IdProducto != null))
            {
                var producto = await _context.Set<Producto>().FindAsync(detalle.IdProducto);
                if (producto == null)
                        throw new Exception($"Producto {detalle.IdProducto} no existe");
                if (producto.Stock < detalle.Cantidad)
                        throw new Exception($"Stock insuficiente para {producto.Nombre}");
                producto.Stock -= detalle.Cantidad;
            }
            // 2. Agregar la factura (EF inserta también los FacturaDetalle)
            await _context.Set<Factura>().AddAsync(entity);
            // 3. Un solo SaveChanges: todo se guarda o nada
            await _context.SaveChangesAsync();
            return entity.IdFactura;
        }

        public async Task<Factura> FindByIdAsync(int id)
        {
            var @object = await _context.Set<Factura>()
               .Include(x => x.FacturaDetalle).ThenInclude(d => d.IdProductoNavigation)
               .Include(x => x.FacturaDetalle).ThenInclude(d => d.IdServicioNavigation)
               .Include(x => x.IdClienteNavigation)
               .Include(x => x.IdArtistaNavigation)
               .Where(x => x.IdFactura == id).FirstOrDefaultAsync();

            return @object!;
        }
        public async Task<ICollection<Factura>> ListAsync()
        {
            var collection = await _context.Set<Factura>()
                                            .Include(x => x.IdClienteNavigation)
                                            .OrderByDescending(x => x.FechaFactura)
                                            .ThenByDescending(x => x.IdFactura)
                                            .AsNoTracking()
                                            .ToListAsync();
            return collection;
        }
        public async Task<int> GetNextNumberFactura()
        {
            int current = 0;

            string sql = string.Format("SELECT IDENT_CURRENT ('Factura') AS Current_Identity;");

            System.Data.DataTable dataTable = new System.Data.DataTable();

            System.Data.Common.DbConnection connection = _context.Database.GetDbConnection();
            System.Data.Common.DbProviderFactory dbFactory = System.Data.Common.DbProviderFactories.GetFactory(connection!)!;
            using (var cmd = dbFactory!.CreateCommand())
            {
                cmd!.Connection = connection;
                cmd.CommandText = sql;
                using (System.Data.Common.DbDataAdapter adapter = dbFactory.CreateDataAdapter()!)
                {
                    adapter.SelectCommand = cmd;
                    adapter.Fill(dataTable);
                }
            }

            current = Convert.ToInt32(dataTable.Rows[0][0].ToString());
            return await Task.FromResult(current);
        }

        public async Task<Factura> FindByIdChangeAsync(int id)
        {
            var @object = await _context.Set<Factura>()
                .Where(x => x.IdFactura == id).FirstOrDefaultAsync();

            return @object!;
        }
        public async Task<ICollection<Factura>> FacturaByClientId(int id)
        {
            // Historial del cliente: solo sus facturas, la más reciente primero
            var response = await _context.Set<Factura>()
                           .Include(p => p.FacturaDetalle)
                           .Include(p => p.IdClienteNavigation)
                           .Where(p => p.IdCliente == id)
                           .OrderByDescending(p => p.FechaFactura)
                           .ThenByDescending(p => p.IdFactura)
                           .AsNoTracking()
                           .ToListAsync();

            return response;

        }

        public async Task<ICollection<Factura>> ListByEncargadoAsync(int idEncargado)
        {
            // Solo las facturas de la sucursal a la que pertenece el encargado
            var collection = await _context.Set<Factura>()
                                            .Include(x => x.IdClienteNavigation)
                                            .Where(x => x.IdArtistaNavigation.Usuario.Any(u => u.IdUsuario == idEncargado))
                                            .OrderByDescending(x => x.FechaFactura)
                                            .ThenByDescending(x => x.IdFactura)
                                            .AsNoTracking()
                                            .ToListAsync();
            return collection;
        }

        public async Task FacturarProformaAsync(Factura entity)
        {
            // Se actualiza la MISMA fila de la proforma: UX_Factura_Cita no permite otra factura para la cita
            var factura = await _context.Set<Factura>()
                                        .Include(x => x.FacturaDetalle)
                                        .Where(x => x.IdFactura == entity.IdFactura).FirstOrDefaultAsync();
            if (factura == null || factura.Estado != "Proforma")
                throw new Exception("La proforma no existe o ya fue facturada");

            // 1. Descontar stock de cada producto del detalle
            foreach (var detalle in entity.FacturaDetalle.Where(d => d.IdProducto != null))
            {
                var producto = await _context.Set<Producto>().FindAsync(detalle.IdProducto);
                if (producto == null)
                    throw new Exception($"Producto {detalle.IdProducto} no existe");
                if (producto.Stock < detalle.Cantidad)
                    throw new Exception($"Stock insuficiente para {producto.Nombre}");
                producto.Stock -= detalle.Cantidad;
            }
            // 2. Reemplazar el detalle de la proforma por el que quedó en pantalla
            _context.Set<FacturaDetalle>().RemoveRange(factura.FacturaDetalle.ToList());
            foreach (var detalle in entity.FacturaDetalle)
            {
                detalle.IdFacturaDetalle = 0;
                detalle.IdFactura = factura.IdFactura;
                await _context.Set<FacturaDetalle>().AddAsync(detalle);
            }
            // 3. Encabezado: pasa a Firme con los nuevos totales
            factura.Estado = "Firme";
            factura.FechaFactura = entity.FechaFactura;
            factura.Subtotal = entity.Subtotal;
            factura.PorcentajeImpuesto = entity.PorcentajeImpuesto;
            factura.MontoImpuesto = entity.MontoImpuesto;
            factura.Total = entity.Total;
            factura.MetodoPago = entity.MetodoPago;
            factura.MontoRecibido = entity.MontoRecibido;
            factura.Vuelto = entity.Vuelto;
            // 4. Un solo SaveChanges: todo se guarda o nada
            await _context.SaveChangesAsync();
        }

    }
}