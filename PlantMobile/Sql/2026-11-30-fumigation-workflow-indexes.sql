/* Run once on PlantQuarantine_New after reviewing it on a staging copy.
   Every index is filtered to active records where possible. */
SET NOCOUNT ON;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.Im_Fumigation') AND name=N'IX_Im_Fumigation_ActiveWorkflow')
    CREATE INDEX IX_Im_Fumigation_ActiveWorkflow ON dbo.Im_Fumigation
    (Request_Id, Source_ResultStatus, Source_Distribution_Result_ID, ID DESC)
    INCLUDE (Lot_Category_ID, Lot_Result_ID, Weight, WeightUnit, WorkflowStatus, Port_Id, User_Creation_Id)
    WHERE User_Deletion_Id IS NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.Im_Fumigation_Distribution') AND name=N'IX_Im_FumigationDistribution_ActiveFumigation')
    CREATE INDEX IX_Im_FumigationDistribution_ActiveFumigation ON dbo.Im_Fumigation_Distribution
    (Fumigation_ID, Status, ID DESC)
    INCLUDE (AssignedQuantity, QuantityUnit, Supervisor_User_ID, Port_ID, User_Creation_Date)
    WHERE User_Deletion_Id IS NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.Im_Fumigation_Distribution_Result') AND name=N'IX_Im_FumigationDistributionResult_Final')
    CREATE INDEX IX_Im_FumigationDistributionResult_Final ON dbo.Im_Fumigation_Distribution_Result
    (Distribution_ID, IsFinalResult, ID DESC)
    INCLUDE (ResultStatus, ResultNotes, User_Creation_Date, User_Updation_Date)
    WHERE User_Deletion_Id IS NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.Im_Fumigation_Execution') AND name=N'IX_Im_FumigationExecution_Distribution')
    CREATE INDEX IX_Im_FumigationExecution_Distribution ON dbo.Im_Fumigation_Execution
    (Distribution_ID, ID DESC)
    INCLUDE (QuantityKg, CreatedAt, ResultText, ExportCountryId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.Im_Fumigation_Release_Request') AND name=N'IX_Im_FumigationRelease_ActiveFumigation')
    CREATE INDEX IX_Im_FumigationRelease_ActiveFumigation ON dbo.Im_Fumigation_Release_Request
    (Fumigation_ID, ID DESC)
    INCLUDE (ReleasedQuantity, QuantityUnit, User_Creation_Date)
    WHERE User_Deletion_Id IS NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.Im_CheckRequest_Items_Lot_Result') AND name=N'IX_Im_LotResult_ActiveStatus')
    CREATE INDEX IX_Im_LotResult_ActiveStatus ON dbo.Im_CheckRequest_Items_Lot_Result
    (Im_CheckRequest_Items_Lot_Category_ID, IS_Status, IS_Status_Committee, ID DESC)
    INCLUDE (Nots)
    WHERE User_Deletion_Id IS NULL;
