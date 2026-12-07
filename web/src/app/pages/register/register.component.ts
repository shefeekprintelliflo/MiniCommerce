import { NgFor, NgIf } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormsModule, NgForm } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Button } from 'primeng/button';
import { Card } from 'primeng/card';
import { InputText } from 'primeng/inputtext';
import { Message } from 'primeng/message';
import { Password } from 'primeng/password';
import { AuthService } from '../../core/auth/auth.service';
import { messagesFromError } from '../../core/auth/api-error';
import { PasswordMatchDirective, PasswordRulesDirective } from '../../core/auth/password-validators.directive';

@Component({
  selector: 'app-register',
  imports: [
    NgIf,
    NgFor,
    FormsModule,
    RouterLink,
    Button,
    Card,
    InputText,
    Message,
    Password,
    PasswordRulesDirective,
    PasswordMatchDirective
  ],
  templateUrl: './register.component.html',
})
export class RegisterComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected model = { email: '', password: '', confirmPassword: '' };

  protected readonly submitting = signal(false);
  protected readonly errors = signal<string[]>([]);
  protected readonly registeredEmail = signal<string | null>(null);

  protected submit(form: NgForm): void {
    if (form.invalid) {
      form.control.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.errors.set([]);

    const { email, password } = this.model;

    this.auth.register({ email, password }).subscribe({
      next: (response) => {
        this.submitting.set(false);
        this.registeredEmail.set(response.email);
        form.resetForm();
        this.model = { email: '', password: '', confirmPassword: '' };
        this.router.navigateByUrl('/login');
      },
      error: (error) => {
        this.submitting.set(false);
        this.errors.set(messagesFromError(error, 'Registration failed. Please try again.'));
      }
    });
  }
}
