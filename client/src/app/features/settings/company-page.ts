import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { CompaniesApi, Company } from '../../core/api/companies-api.service';
import { applyProblemDetails } from '../../core/api/problem-details';
import { AuthService } from '../../core/auth/auth.service';
import { FieldError } from '../../shared/field-error/field-error';
import { taxNumber } from '../../shared/validators';

const createdFormat = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' });

@Component({
  selector: 'app-company-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, FieldError],
  templateUrl: './company-page.html',
})
export class CompanyPage implements OnInit {
  private readonly api = inject(CompaniesApi);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly auth = inject(AuthService);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    taxNumber: ['', taxNumber],
  });
  protected readonly state = signal<'loading' | 'ready' | 'error'>('loading');
  protected readonly company = signal<Company | null>(null);
  protected readonly busy = signal(false);
  protected readonly message = signal<string | null>(null);
  protected readonly success = signal<string | null>(null);

  protected readonly createdAtText = (iso: string): string => createdFormat.format(new Date(iso));

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.state.set('loading');
    this.api
      .getMine()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (company) => {
          this.show(company);
          this.state.set('ready');
        },
        error: () => this.state.set('error'),
      });
  }

  private show(company: Company): void {
    this.company.set(company);
    this.form.reset({ name: company.name, taxNumber: company.taxNumber ?? '' });
    // Viewers read only; the API rejects their PUT anyway.
    if (this.auth.isManager()) this.form.enable();
    else this.form.disable();
  }

  protected submit(): void {
    if (!this.auth.isManager()) return;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.message.set(null);
    this.success.set(null);
    const value = this.form.getRawValue();
    this.api.updateMine({ name: value.name.trim(), taxNumber: value.taxNumber.trim() || null }).subscribe({
      next: (company) => {
        this.busy.set(false);
        this.show(company);
        this.success.set('Şirket bilgileri kaydedildi.');
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.message.set(applyProblemDetails(this.form, error));
      },
    });
  }
}
