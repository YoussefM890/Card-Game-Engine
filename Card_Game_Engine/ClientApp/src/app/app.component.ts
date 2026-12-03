import {Component, OnInit, inject} from '@angular/core';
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
  ngOnInit() {
    this.signalRService.startConnection();
  }
}
