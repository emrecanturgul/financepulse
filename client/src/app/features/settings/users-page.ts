import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { applyProblemDetails } from '../../core/api/problem-details';
import { UsersApi } from '../../core/api/users-api.service';
import { ROLE_LABELS } from '../../core/auth/auth.models';
import { FieldError } from '../../shared/field-error/field-error';

@Component({
  selector: 'app-users-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, FieldError],
  templateUrl: './users-page.html',
})
export class UsersPage {
  private readonly api = inject(UsersApi);

  protected readonly roles = Object.entries(ROLE_LABELS).map(([value, label]) => ({ value, label }));
  protected readonly form = inject(FormBuilder).nonNullable.group({
    fullName: ['', Validators.required],
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
    role: ['Viewer' as 'Manager' | 'Viewer', Validators.required],
  });
  protected readonly busy = signal(false);
  protected readonly message = signal<string | null>(null);
  protected readonly success = signal<string | null>(null);

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.message.set(null);
    this.success.set(null);
    const request = this.form.getRawValue();
    this.api.create(request).subscribe({
      next: () => {
        this.busy.set(false);
        this.success.set(`${request.fullName} kullanıcısı eklendi.`);
        this.form.reset({ fullName: '', email: '', password: '', role: 'Viewer' });
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.message.set(applyProblemDetails(this.form, error));
      },
    });
  }
}
