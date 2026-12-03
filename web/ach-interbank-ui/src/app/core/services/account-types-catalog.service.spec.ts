import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { environment } from '../../../environments/environment';
import { AccountTypeEnum } from '../models/transaction-types.model';
import { AccountTypesCatalogService } from './account-types-catalog.service';

const endpoint = `${environment.apiBaseUrl.replace(/\/+$/, '')}/catalog-types/account-types`;
const rows = [
  { code: '3', name: 'Depósito electrónico desde BD' },
  { code: '1', name: 'Corriente desde BD' },
  { code: '2', name: 'Ahorros desde BD' }
];

describe('AccountTypesCatalogService', () => {
  let service: AccountTypesCatalogService;
  let http: HttpTestingController;
  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), AccountTypesCatalogService] });
    service = TestBed.inject(AccountTypesCatalogService);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('consulta el endpoint REST y usa los nombres de la respuesta y códigos numéricos', () => {
    service.load();
    expect(service.loading()).toBeTrue();
    expect(service.ready()).toBeFalse();
    const request = http.expectOne(endpoint);
    expect(request.request.method).toBe('GET');
    request.flush(rows);
    expect(service.ready()).toBeTrue();
    expect(service.options().map(item => item.code)).toEqual([1, 2, 3]);
    expect(service.label(AccountTypeEnum.Savings)).toBe('Ahorros desde BD');
    expect(service.contains(AccountTypeEnum.Savings)).toBeTrue();
    expect(service.contains('2')).toBeFalse();
  });

  it('bloquea el uso del catálogo si falla la API y permite reintentar', () => {
    service.load();
    http.expectOne(endpoint).flush('Error', { status: 503, statusText: 'Unavailable' });
    expect(service.error()).toBeTruthy();
    expect(service.ready()).toBeFalse();
    expect(service.options()).toEqual([]);
    expect(service.contains(1)).toBeFalse();
    service.load();
    http.expectOne(endpoint).flush(rows);
    expect(service.ready()).toBeTrue();
  });

  it('acepta un subconjunto válido sin habilitar los códigos eliminados', () => {
    service.load();
    http.expectOne(endpoint).flush([rows[2]]);
    expect(service.ready()).toBeTrue();
    expect(service.options().map(item => item.code)).toEqual([2]);
    expect(service.contains(1)).toBeFalse();
    expect(service.contains(2)).toBeTrue();
  });

  it('conserva la etiqueta histórica de un tipo inactivo sin permitir seleccionarlo', () => {
    service.load();
    http.expectOne(endpoint).flush(rows.map(row => ({ ...row, isActive: row.code !== '2' })));
    expect(service.options().map(item => item.code)).toEqual([1, 2, 3]);
    expect(service.activeOptions().map(item => item.code)).toEqual([1, 3]);
    expect(service.contains(2)).toBeFalse();
    expect(service.label(2)).toBe('Ahorros desde BD');
  });

  it('bloquea un catálogo vacío, duplicado o con códigos incompatibles', () => {
    for (const invalid of [[], [rows[0], rows[0], rows[2]], [...rows.slice(0, 2), { code: '4', name: 'Otro' }]]) {
      service.load();
      http.expectOne(endpoint).flush(invalid);
      expect(service.ready()).toBeFalse();
      expect(service.error()).toBeTruthy();
      expect(service.options()).toEqual([]);
    }
  });
});
