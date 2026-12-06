# Compatibility entry point: RodajeEN must not publish to Rodaje's original repository.
[CmdletBinding()]
param(
    [string]$Version = '',
    [string]$Salida = '',
    [switch]$Borrador
)

throw 'RodajeEN release publishing is disabled in this checkout. Build and inspect local artifacts instead.'
