/*!
 * Copyright (C) Microsoft Corporation. All rights reserved.
 * This file is auto-generated. Do not modify it manually.
 * Changes to this file may be overwritten.
 */

export const dataSourcesInfo = {
  "vdl_calculerrentabilite": {
    "tableId": "",
    "version": "",
    "primaryKey": "",
    "dataSourceType": "Dataverse",
    "apis": {
      "vdl_CalculerRentabilite": {
        "path": "/api/data/v9.2/vdl_CalculerRentabilite",
        "method": "POST",
        "parameters": [
          {
            "name": "DevisId",
            "in": "body",
            "required": true,
            "type": "string",
            "format": "guid"
          }
        ],
        "responseInfo": {
          "200": {
            "type": "object"
          }
        }
      }
    }
  },
  "vdl_devises": {
    "tableId": "",
    "version": "",
    "primaryKey": "vdl_devisid",
    "dataSourceType": "Dataverse",
    "apis": {}
  },
  "vdl_produitdevises": {
    "tableId": "",
    "version": "",
    "primaryKey": "vdl_produitdevisid",
    "dataSourceType": "Dataverse",
    "apis": {}
  }
};
