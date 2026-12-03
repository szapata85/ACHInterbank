import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { map, take } from 'rxjs';
import { CatalogTypesApiService } from '../../features/catalogs/services/catalog-types-api.service';
import { CatalogTypeItem } from '../../features/catalogs/models/catalog-type.model';
import { TransactionTypeEnum } from '../models/transaction-types.model';

export interface TransactionTypeOption { code: TransactionTypeEnum; name: string; isActive?: boolean; }

export function parseTransactionTypes(items: CatalogTypeItem[]): TransactionTypeOption[] {
  const known = Object.values(TransactionTypeEnum).filter((value): value is TransactionTypeEnum => typeof value === 'number');
  if (!Array.isArray(items)) throw new Error('Catálogo inválido');
  const options = items.map(item => {
    const code = Number(item.code) as TransactionTypeEnum;
    if (!known.includes(code) || String(code) !== item.code || typeof item.name !== 'string' || !item.name.trim()) {
      throw new Error('Tipo de transacción inválido');
    }
    if (item.isActive != null && typeof item.isActive !== 'boolean') throw new Error('Estado de catálogo inválido');
    return item.isActive === false ? { code, name: item.name, isActive: false } : { code, name: item.name };
  });
  if (new Set(options.map(option => option.code)).size !== options.length) throw new Error('Tipos duplicados');
  return options.sort((a, b) => a.code - b.code);
}

@Injectable()
export class TransactionTypesCatalogService {
  private readonly api = inject(CatalogTypesApiService);
  private readonly destroyRef = inject(DestroyRef);
  readonly options = signal<TransactionTypeOption[]>([]);
  readonly activeOptions = computed(() => this.options().filter(option => option.isActive !== false));
  readonly loading = signal(false);
  readonly error = signal('');
  // The CFA creation flow remains debit-only; the catalog is not an authorization rule.
  readonly originOptions = computed(() => this.activeOptions().filter(option => option.code === TransactionTypeEnum.Debit));
  readonly ready = computed(() => !this.loading() && !this.error() && this.originOptions().length > 0);

  load(): void {
    if (this.loading()) return;
    this.options.set([]);
    this.error.set('');
    this.loading.set(true);
    this.api.list('transaction-types').pipe(map(parseTransactionTypes), take(1), takeUntilDestroyed(this.destroyRef)).subscribe({
      next: options => {
        this.options.set(options);
        if (!this.activeOptions().length) this.error.set('No hay tipos de transacción activos en el catálogo.');
        this.loading.set(false);
      },
      error: () => { this.error.set('No fue posible cargar los tipos de transacción. Reintenta la consulta.'); this.loading.set(false); }
    });
  }

  readonly available = computed(() => !this.loading() && !this.error() && this.activeOptions().length > 0);
  contains(code: unknown): boolean { return this.available() && this.activeOptions().some(option => option.code === code); }
  label(code: number): string { return this.options().find(option => option.code === code)?.name ?? `Tipo de transacción (${code})`; }

  containsOriginType(code: unknown): boolean {
    return this.ready() && this.originOptions().some(option => option.code === code);
  }
}
