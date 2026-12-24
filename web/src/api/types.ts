// Mirrors of the API's records (field names camelCase, enums as strings). Keep in step with the .NET DTOs.

export type OrderType = "Delivery" | "Pickup";
export type OrderStatus =
  | "Pending" | "Confirmed" | "Preparing" | "Ready" | "OutForDelivery" | "Completed" | "Cancelled";
export type DayName = "Sunday" | "Monday" | "Tuesday" | "Wednesday" | "Thursday" | "Friday" | "Saturday";

export interface OrderItemOptionDto { optionId: string; optionGroupName: string; optionName: string; priceDelta: number }
export interface OrderItemDto {
  id: string; productId: string; productName: string; unitPrice: number; quantity: number; lineTotal: number;
  note: string | null; options: OrderItemOptionDto[];
}
export interface OrderDto {
  id: string; orderNumber: number; conversationId: string; customerId: string; orderType: OrderType;
  status: OrderStatus; subtotal: number; deliveryFee: number; total: number; customerName: string;
  customerPhone: string; deliveryAddress: string | null; customerNote: string | null; createdAt: string;
  updatedAt: string; items: OrderItemDto[];
}

export interface CategoryDto { id: string; name: string; sortOrder: number; isActive: boolean }
export interface CategoryRequest { name: string; sortOrder: number }

export interface OptionDto { id: string; name: string; priceDelta: number; isAvailable: boolean; sortOrder: number }
export interface OptionRequest { name: string; priceDelta: number; isAvailable: boolean; sortOrder: number }
export interface OptionGroupDto {
  id: string; name: string; isRequired: boolean; minSelect: number; maxSelect: number; sortOrder: number;
  options: OptionDto[];
}
export interface OptionGroupRequest { name: string; isRequired: boolean; minSelect: number; maxSelect: number; sortOrder: number }
export interface ProductDto {
  id: string; categoryId: string; name: string; description: string | null; basePrice: number;
  isAvailable: boolean; isActive: boolean; sortOrder: number; optionGroups: OptionGroupDto[];
}
export interface ProductRequest {
  categoryId: string; name: string; description: string | null; basePrice: number; isAvailable: boolean; sortOrder: number;
}

/** Times are "HH:mm:ss". ClosesAt ≤ OpensAt means the range runs past midnight. */
export interface OpeningHourDto { day: DayName; opensAt: string; closesAt: string }
export interface RestaurantAdminDto {
  id: string; name: string; slug: string; phone: string | null; address: string | null; currency: string;
  timeZone: string; acceptsDelivery: boolean; acceptsPickup: boolean; deliveryFee: number; minOrderAmount: number;
  openingHours: OpeningHourDto[];
}
export interface RestaurantUpdateRequest {
  name: string; phone: string | null; address: string | null; timeZone: string; acceptsDelivery: boolean;
  acceptsPickup: boolean; deliveryFee: number; minOrderAmount: number; openingHours: OpeningHourDto[];
}

export interface TenantSummaryDto {
  id: string; name: string; slug: string; isActive: boolean; ownerEmail: string | null; createdAt: string;
}
export interface CreateTenantRequest {
  name: string; slug: string; phone: string | null; address: string | null; acceptsDelivery: boolean;
  acceptsPickup: boolean; deliveryFee: number; minOrderAmount: number; ownerEmail: string; ownerPassword: string;
}

export interface MeDto { id: string; email: string; role: "Admin" | "RestaurantOwner"; tenantId: string | null; tenantName: string | null }
