# ClientApp

The Card Game Engine frontend: Angular 21 with Angular Material. Needs Node.js 20.19+ or 22.12+.

## Development server

Run `npm start` (`ng serve`) for a dev server on `http://localhost:4200/`. It forwards `/api` and `/connect` (SignalR)
to the backend on `http://localhost:5000` (see `proxy.conf.json`) and reloads by itself when a source file changes.

## Build

Run `npm run build` (`ng build`). The build is written straight into `../wwwroot`, which the ASP.NET backend serves.

## Code scaffolding

Run `ng generate component component-name` to generate a new component. You can also use
`ng generate directive|pipe|service|class|guard|interface|enum`.

## Further help

To get more help on the Angular CLI use `ng help` or see the [Angular CLI reference](https://angular.dev/cli).
