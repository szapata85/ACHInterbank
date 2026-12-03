import { DestroyRef, Injectable, inject, signal, computed } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { map, take } from 'rxjs';
import { CatalogTypesApiService } from '../../features/catalogs/services/catalog-types-api.service';
import { CatalogTypeItem } from '../../features/catalogs/models/catalog-type.model';
import { AccountTypeEnum } from '../models/transaction-types.model';

export interface AccountTypeOption { code: AccountTypeEnum; name: string; isActive?: boolean; }

// Administrative deletion may leave a subset. Reject invalid/duplicate codes, not valid subsets.
export function parseAccountTypes(items: CatalogTypeItem[]): AccountTypeOption[] {
  const expected = Object.values(AccountTypeEnum).filter((value): value is AccountTypeEnum => typeof value === 'number');
  if (!Array.isArray(items)) throw new Error('Catálogo inválido');
  const options = items.map(item => {
    const code = Number(item.code) as AccountTypeEnum;
    if (!expected.includes(code) || String(code) !== item.code || typeof item.name !== 'string' || !item.name.trim()) {
      throw new Error('Tipo de cuenta inválido');
    }
    if (item.isActive != null && typeof item.isActive !== 'boolean') throw new Error('Estado de catálogo inválido');
    return item.isActive === false ? { code, name: item.name, isActive: false } : { code, name: item.name };
  });
  if (new Set(options.map(option => option.code)).size !== options.length) throw new Error('Tipos de cuenta duplicados');
  return options.sort((a, b) => a.code - b.code);
}

// Provided by each consuming screen: no cross-session cache or local fallback.
@Injectable()
export class AccountTypesCatalogService {
  private readonly api = inject(CatalogTypesApiService);
  private readonly destroyRef = inject(DestroyRef);
  readonly options = signal<AccountTypeOption[]>([]);
  readonly activeOptions = computed(() => this.options().filter(option => option.isActive !== false));
  readonly loading = signal(false);
  readonly error = signal('');
  readonly ready = computed(() => !this.loading() && !this.error() && this.activeOptions().length > 0);

  load(): void {
    if (this.loading()) return;
    this.options.set([]);
    this.error.set('');
    this.loading.set(true);
    this.api.list('account-types').pipe(map(parseAccountTypes), take(1), takeUntilDestroyed(this.destroyRef)).subscribe({
      next: options => {
        this.options.set(options);
        if (!this.activeOptions().length) this.error.set('No hay tipos de cuenta registrados. Consulta con el administrador y reintenta.');
        this.loading.set(false);
      },
      error: () => { this.error.set('No fue posible cargar los tipos de cuenta. Reintenta la consulta.'); this.loading.set(false); }
    });
  }

  contains(code: unknown): boolean {
    return this.ready() && this.activeOptions().some(option => option.code === code);
  }

  label(code: number): string {
    return this.options().find(option => option.code === code)?.name ?? `Tipo de cuenta (${code})`;
  }
}
