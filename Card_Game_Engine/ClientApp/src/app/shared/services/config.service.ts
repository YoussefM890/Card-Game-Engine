import {Injectable, DOCUMENT, inject} from '@angular/core';


@Injectable({
  providedIn: 'root'
})
export class ConfigService {
  private document = inject<Document>(DOCUMENT);


  get baseUrl(): string {
    return `${this.document.location.protocol}//${this.document.location.host}`;
  }
}
