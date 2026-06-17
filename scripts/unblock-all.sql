UPDATE "Devices" SET "Status" = 'approved', "UpdatedAt" = NOW() WHERE "Status" = 'blocked';
