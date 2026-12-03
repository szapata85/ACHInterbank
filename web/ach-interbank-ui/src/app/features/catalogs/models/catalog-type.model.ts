export interface CatalogTypeItem {
  code: string;
  name: string;
  description?: string | null;
  isActive?: boolean | null;
}

export interface CatalogTypeUpsertRequest {
  code: string;
  name: string;
  description?: string | null;
  isActive?: boolean | null;
}
