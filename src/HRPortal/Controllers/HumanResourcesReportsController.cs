using HRPortal.Data;
using HRPortal.Models;
using HRPortal.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HRPortal.Controllers;
[Authorize]
public class HumanResourcesReportsController(HRPortalDbContext db) : Controller
{
 [HttpGet]
 [Authorize(Policy = "Reports.EmployeePositionHistory.View")]
 public async Task<IActionResult> EmployeePositionHistory(int? employeeId,string? position,string? changeType,string? fromJalali,string? toJalali,CancellationToken cancellationToken)
 {
  DateTime? from=null,to=null;
  if(!string.IsNullOrWhiteSpace(fromJalali)){if(PersianDateService.TryParse(fromJalali,out var d))from=d.Date;else ModelState.AddModelError(nameof(fromJalali),"تاریخ شروع شمسی معتبر نیست.");}
  if(!string.IsNullOrWhiteSpace(toJalali)){if(PersianDateService.TryParse(toJalali,out var d))to=d.Date;else ModelState.AddModelError(nameof(toJalali),"تاریخ پایان شمسی معتبر نیست.");}
  if(from.HasValue&&to.HasValue&&from>to)ModelState.AddModelError(nameof(toJalali),"تاریخ پایان نباید پیش از تاریخ شروع باشد.");
  var model=new EmployeePositionHistoryReportViewModel{EmployeeId=employeeId,Position=position?.Trim()??"",ChangeType=string.IsNullOrWhiteSpace(changeType)?"all":changeType,From=from,To=to};
  var employees=await db.Employees.AsNoTracking().OrderBy(x=>x.LastName).ThenBy(x=>x.FirstName)
   .Select(x=>new{x.Id,x.PersonnelNumber,FullName=x.FirstName+" "+x.LastName}).ToListAsync(cancellationToken);
  model.EmployeeOptions=employees.Select(x=>new EmployeePositionHistoryEmployeeOption{Id=x.Id,PersonnelNumber=x.PersonnelNumber,FullName=x.FullName}).ToList();
  var active=await db.OrganizationStructureRevisions.AsNoTracking().Where(x=>x.IsFinalized&&x.EffectiveDate<=DateTime.Today)
   .OrderByDescending(x=>x.EffectiveDate).ThenByDescending(x=>x.FinalizedAt).ThenByDescending(x=>x.CreatedAt).FirstOrDefaultAsync(cancellationToken);
  if(active==null)ViewBag.NoFinalizedStructure=true;
  else
  {
   var nodes=await db.OrganizationNodes.AsNoTracking().Where(x=>x.OrganizationStructureRevisionId==active.Id&&x.IsActive)
    .Select(x=>new{x.Code,x.PositionHolderEmployeeId,x.AssignedEmployeeIdsCsv}).ToListAsync(cancellationToken);
   var assignments=nodes.SelectMany(n=>WorkflowPositionAssignmentResolver.GetAssignedEmployeeIds(n.AssignedEmployeeIdsCsv,n.PositionHolderEmployeeId).Select(id=>new{EmployeeId=id,n.Code})).ToList();
   var assigned=assignments.Select(x=>x.EmployeeId).Distinct().Count();
   model.StatusAsOf=active.EffectiveDate;model.TotalEmployees=await db.Employees.AsNoTracking().CountAsync(x=>x.Status=="فعال",cancellationToken);
   model.AssignedEmployees=assigned;model.UnassignedEmployees=Math.Max(0,model.TotalEmployees-assigned);
   model.TotalActivePositions=nodes.Count;model.OccupiedPositions=assignments.Select(x=>x.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count();
   model.VacantPositions=Math.Max(0,model.TotalActivePositions-model.OccupiedPositions);
   model.MultiEmployeePositions=assignments.GroupBy(x=>x.Code,StringComparer.OrdinalIgnoreCase).Count(g=>g.Count()>1);
   model.EmployeesWithMultipleAssignments=assignments.GroupBy(x=>x.EmployeeId).Count(g=>g.Count()>1);
   model.AssignmentCoveragePercent=model.TotalEmployees==0?0:100d*assigned/model.TotalEmployees;
   model.PositionOccupancyPercent=model.TotalActivePositions==0?0:100d*model.OccupiedPositions/model.TotalActivePositions;
  }
  await EmployeePositionAssignmentHistoryService.BackfillMissingRevisionsAsync(db);
  var q=db.EmployeePositionAssignmentEvents.AsNoTracking().AsQueryable();
  if(employeeId.HasValue)q=q.Where(x=>x.EmployeeId==employeeId.Value);
  if(from.HasValue)q=q.Where(x=>x.EffectiveDate>=from.Value);
  if(to.HasValue)q=q.Where(x=>x.EffectiveDate<=to.Value);
  var events=await q.OrderByDescending(x=>x.OccurredAtUtc).ThenByDescending(x=>x.Id).ToListAsync(cancellationToken);
  IEnumerable<EmployeePositionAssignmentEvent> filtered=events;
  if(!string.IsNullOrWhiteSpace(model.Position)){var term=model.Position;filtered=filtered.Where(x=>x.FromPositionTitle.Contains(term,StringComparison.OrdinalIgnoreCase)||x.ToPositionTitle.Contains(term,StringComparison.OrdinalIgnoreCase)||x.FromPositionCode.Contains(term,StringComparison.OrdinalIgnoreCase)||x.ToPositionCode.Contains(term,StringComparison.OrdinalIgnoreCase));}
  var allFiltered=filtered.ToList();
  model.TotalChangesCount=allFiltered.Count;
  model.TransferCount=allFiltered.Count(x=>x.EventType=="Transfer");
  model.AssignedCount=allFiltered.Count(x=>x.EventType=="Assigned");
  model.UnassignedCount=allFiltered.Count(x=>x.EventType=="Unassigned");
  if(changeType is "Transfer" or "Assigned" or "Unassigned")
      allFiltered=allFiltered.Where(x=>x.EventType==changeType).ToList();
  model.Rows=allFiltered.Select(x=>new EmployeePositionHistoryRow{EmployeeId=x.EmployeeId,PersonnelNumber=x.PersonnelNumberSnapshot,EmployeeName=x.EmployeeNameSnapshot,
   EffectiveDate=x.EffectiveDate,ChangeType=x.EventType,FromPositionCode=x.FromPositionCode,FromPositionTitle=x.FromPositionTitle,
   ToPositionCode=x.ToPositionCode,ToPositionTitle=x.ToPositionTitle,RankType=x.RankTypeSnapshot,RevisionCode=x.RevisionCodeSnapshot,
   RevisionTitle=x.RevisionTitleSnapshot,OccurredAtUtc=x.OccurredAtUtc,ActorUserName=x.ActorUserName,IsReconstructed=x.IsReconstructed}).ToList();
  return View(model);
 }
}
