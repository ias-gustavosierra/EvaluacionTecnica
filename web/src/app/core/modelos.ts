export interface Asesora {
  codigo: string; nombre: string; documento: string; celular: string; direccionEntrega: string;
  estado: 'Activa' | 'Suspendida'; cupoDisponible: number; pedidoCampanaActual: string | null;
}
export interface LineaPedido { codigo: string; cantidad: number | null }
export interface SolicitudPedido { lineas: LineaPedido[]; direccionEntrega: string; celularContacto: string }
export interface PedidoCreado {
  id: string; campana: string; valorCatalogo: number; ganancia: number; ayudasVentas: number;
  valorAPagar: number; cupoDisponible: number;
}
export interface ErrorCampo { campo: string; codigo: string; mensaje: string }
export interface ErrorNegocio { codigo: string; mensaje: string }

export const CAMPANA_ACTUAL = '2027-03';
