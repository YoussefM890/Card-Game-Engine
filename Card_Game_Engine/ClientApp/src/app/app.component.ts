import {Component, OnInit, inject} from '@angular/core';
import {toSignal} from "@angular/core/rxjs-interop";
import {RouterOutlet} from '@angular/router';

import {FormBuilder, FormGroup, ReactiveFormsModule} from "@angular/forms";







import {SignalRService} from "./shared/services/signalr.service";

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, ReactiveFormsModule],
  templateUrl: './app.component.html',
  styleUrl: './app.component.scss'
})
export class AppComponent implements OnInit{
  private fb = inject(FormBuilder);
  private signalRService = inject(SignalRService);

  title = 'ClientApp';
  connectionState = toSignal(this.signalRService.connectionState$);
  ngOnInit() {
    this.signalRService.startConnection();
  }
}
