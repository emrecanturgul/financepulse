import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AuthService } from '../../core/auth/auth.service';
import { CategoriesPage } from './categories-page';

const categories = [
  { id: 'c1', name: 'Hizmet geliri', type: 'Income' },
  { id: 'c2', name: 'Kira', type: 'Expense' },
  { id: 'c3', name: 'Maaş', type: 'Expense' },
];

describe('CategoriesPage', () => {
  let http: HttpTestingController;

  function create(manager: boolean) {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { isManager: signal(manager) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(CategoriesPage);
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: '/api/categories' }).flush(categories);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const button = (text: string) =>
      Array.from(root.querySelectorAll('button')).find((b) => b.textContent!.trim() === text) as HTMLButtonElement;
    return { fixture, root, button };
  }

  afterEach(() => http.verify());

  it('groups categories under Gelir and Gider', () => {
    const { root } = create(true);
    const groups = Array.from(root.querySelectorAll('section.group'));
    expect(groups.map((g) => g.querySelector('h2')!.textContent)).toEqual(['Gelir', 'Gider']);
    expect(Array.from(groups[1].querySelectorAll('.name')).map((n) => n.textContent)).toEqual(['Kira', 'Maaş']);
  });

  it('Viewer sees the list but no write controls', () => {
    const { root } = create(false);
    expect(root.querySelectorAll('.name').length).toBe(3);
    expect(root.querySelector('form.add')).toBeNull();
    expect(root.querySelectorAll('li button').length).toBe(0);
  });

  it('shows the error state with retry', () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { isManager: signal(true) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(CategoriesPage);
    fixture.detectChanges();
    http.expectOne('/api/categories').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('[role="alert"]')!.textContent).toContain('Kategoriler şu anda alınamadı.');
    Array.from(root.querySelectorAll('button')).find((b) => b.textContent!.trim() === 'Tekrar dene')!.click();
    http.expectOne('/api/categories').flush([]);
  });

  it('adds a category and keeps the list ordered', () => {
    const { fixture, root } = create(true);
    const name = root.querySelector('#cat-name') as HTMLInputElement;
    name.value = ' Ar-Ge ';
    name.dispatchEvent(new Event('input'));
    const type = root.querySelector('#cat-type') as HTMLSelectElement;
    type.value = 'Expense';
    type.dispatchEvent(new Event('change'));
    (root.querySelector('form.add') as HTMLFormElement).dispatchEvent(new Event('submit'));
    const req = http.expectOne({ method: 'POST', url: '/api/categories' });
    expect(req.request.body).toEqual({ name: 'Ar-Ge', type: 'Expense' });
    req.flush({ id: 'c4', name: 'Ar-Ge', type: 'Expense' });
    fixture.detectChanges();
    const expense = root.querySelectorAll('section.group')[1];
    expect(Array.from(expense.querySelectorAll('.name')).map((n) => n.textContent)).toEqual(['Ar-Ge', 'Kira', 'Maaş']);
    expect(root.textContent).toContain('"Ar-Ge" kategorisi eklendi.');
  });

  it('requires a name when adding', () => {
    const { fixture, root } = create(true);
    (root.querySelector('form.add') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
    http.expectNone('/api/categories');
    expect(root.querySelector('.field-error')!.textContent).toContain('Bu alan zorunludur.');
  });

  it('shows the 409 duplicate-name message from the server when adding', () => {
    const { fixture, root } = create(true);
    const name = root.querySelector('#cat-name') as HTMLInputElement;
    name.value = 'Kira';
    name.dispatchEvent(new Event('input'));
    (root.querySelector('form.add') as HTMLFormElement).dispatchEvent(new Event('submit'));
    http
      .expectOne({ method: 'POST', url: '/api/categories' })
      .flush({ title: 'Çakışma', detail: 'Bu isimde bir kategori zaten var.' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();
    expect(root.querySelector('.alert')!.textContent).toContain('Bu isimde bir kategori zaten var.');
  });

  it('renames a category sending only the name', () => {
    const { fixture, root, button } = create(true);
    root.querySelectorAll<HTMLButtonElement>('li button')[2].click(); // "Adını değiştir" of Kira
    fixture.detectChanges();
    const input = root.querySelector('#rename-c2') as HTMLInputElement;
    expect(input.value).toBe('Kira');
    input.value = 'Ofis kirası';
    input.dispatchEvent(new Event('input'));
    button('Kaydet').click();
    const req = http.expectOne({ method: 'PUT', url: '/api/categories/c2' });
    expect(req.request.body).toEqual({ name: 'Ofis kirası' });
    req.flush({ id: 'c2', name: 'Ofis kirası', type: 'Expense' });
    fixture.detectChanges();
    expect(Array.from(root.querySelectorAll('.name')).map((n) => n.textContent)).toContain('Ofis kirası');
    expect(root.querySelector('form.rename')).toBeNull();
  });

  it('deletes after an in-page confirmation', () => {
    const { fixture, root, button } = create(true);
    root.querySelectorAll<HTMLButtonElement>('li button')[1].click(); // "Sil" of Hizmet geliri
    fixture.detectChanges();
    expect(root.textContent).toContain('Silinsin mi?');
    http.expectNone('/api/categories/c1');
    button('Evet, sil').click();
    http.expectOne({ method: 'DELETE', url: '/api/categories/c1' }).flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    expect(root.querySelectorAll('.name').length).toBe(2);
    expect(root.textContent).toContain('"Hizmet geliri" kategorisi silindi.');
  });

  it('shows the 409 "has transactions" message and keeps the category', () => {
    const { fixture, root, button } = create(true);
    root.querySelectorAll<HTMLButtonElement>('li button')[1].click();
    fixture.detectChanges();
    button('Evet, sil').click();
    http
      .expectOne({ method: 'DELETE', url: '/api/categories/c1' })
      .flush(
        { title: 'Çakışma', status: 409, detail: 'Bu kategoriye ait işlemler var, silinemez.' },
        { status: 409, statusText: 'Conflict' },
      );
    fixture.detectChanges();
    expect(root.querySelector('.alert')!.textContent).toContain('Bu kategoriye ait işlemler var, silinemez.');
    expect(root.querySelectorAll('.name').length).toBe(3);
  });
});
