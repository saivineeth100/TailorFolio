import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { RecipientShell } from './app/recipient-shell/recipient-shell';

bootstrapApplication(RecipientShell, appConfig).catch((err) => console.error(err));
