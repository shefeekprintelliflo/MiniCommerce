 import { Directive, Input, OnChanges, SimpleChanges } from '@angular/core';
import { AbstractControl, NG_VALIDATORS, ValidationErrors, Validator } from '@angular/forms';
import { passwordRules } from './password-rules';

// Template-driven validator: <input appPasswordRules [(ngModel)]="..." />
@Directive({
  selector: '[appPasswordRules][ngModel]',
  providers: [{ provide: NG_VALIDATORS, useExisting: PasswordRulesDirective, multi: true }],
})
export class PasswordRulesDirective implements Validator {
  validate(control: AbstractControl): ValidationErrors | null {
    return passwordRules(control);
  }
}

// Template-driven validator: <input [appPasswordMatch]="model.password" [(ngModel)]="model.confirmPassword" />
// Re-validates whenever the password it is compared against changes.
@Directive({
  selector: '[appPasswordMatch][ngModel]',
  providers: [{ provide: NG_VALIDATORS, useExisting: PasswordMatchDirective, multi: true }],
})
export class PasswordMatchDirective implements Validator, OnChanges {
  @Input('appPasswordMatch') password: string | null = null;

  private onValidatorChange: (() => void) | null = null;

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['password']) {
      this.onValidatorChange?.();
    }
  }

  registerOnValidatorChange(fn: () => void): void {
    this.onValidatorChange = fn;
  }

  validate(control: AbstractControl): ValidationErrors | null {
    const confirm = control.value;
    return this.password && confirm && this.password !== confirm ? { mismatch: true } : null;
  }
}
