export enum ParameterValueTypeEnum {
  Text = 0,
  Select = 1,
  Positions = 2,
  Filter = 3,
  Formula = 4,
  MultiSelect = 5,
  /** A value of the variable chosen in the parameter named by dependsOn; the editor follows its type. */
  VariableValue = 6,
}
