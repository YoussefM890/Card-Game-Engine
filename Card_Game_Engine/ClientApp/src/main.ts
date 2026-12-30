import {bootstrapApplication} from '@angular/platform-browser';
import {appConfig} from './app/app.config';
import {AppComponent} from './app/app.component';
import {showIconsWhenThere} from './app/icons-there';

showIconsWhenThere();
bootstrapApplication(AppComponent, appConfig)
  .catch((err) => console.error(err));
