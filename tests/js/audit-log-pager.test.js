// Checks the audit log's pager markup: plain links (no script to block), every link built from RouteFor so the
// filters and page size travel with it, an accessible current page, and page-size choices within the server's cap.
// Usage, from the repository folder: node tests/js/audit-log-pager.test.js
"use strict";
const fs = require("fs");
const path = require("path");
const web = path.resolve(__dirname, "../../src/StrayPetsAdoption.Web");
const view = fs.readFileSync(path.join(web, "Areas/Admin/Views/AuditLogs/Index.cshtml"), "utf8");
const query = fs.readFileSync(path.join(web, "Services/Moderation/AuditLogQuery.cs"), "utf8");
const request = fs.readFileSync(path.join(web, "Services/Pets/PageRequest.cs"), "utf8");
const viewModel = fs.readFileSync(path.join(web, "Areas/Admin/ViewModels/AuditLogViewModel.cs"), "utf8");

let failures = 0;
const check = (name, ok, detail) => { console.log(ok ? "PASS" : "FAIL", name, ok ? "" : JSON.stringify(detail)); if (!ok) failures++; };

check("the page has no script", !/<script/i.test(view) && !/@section\s+Scripts/.test(view));

const links = [...view.matchAll(/<a\b[^>]*class="page-link"[^>]*>/g)].map(m => m[0]);
check("previous, numbered and next links exist", links.length === 3, links);
check("every pager link keeps the filters via RouteFor", links.every(a => /asp-all-route-data="Model\.RouteFor\(/.test(a)), links);
check("previous and next carry rel", links.some(a => a.includes('rel="prev"')) && links.some(a => a.includes('rel="next"')));
check("the current page is marked aria-current", /aria-current="page"/.test(view));
check("gaps are an ellipsis hidden from screen readers", /aria-hidden="true">…</.test(view));
check("the range indicator is shown", /Showing @results\.FirstItem–@results\.LastItem of @results\.TotalCount/.test(view));

for (const key of ["type", "search", "pageSize", "page"]) {
    check(`RouteFor sets "${key}"`, viewModel.includes(`["${key}"]`));
}

const cap = Number(request.match(/MaxPageSize = (\d+);/)?.[1]);
const choices = (query.match(/PageSizeChoices \{ get; \} = \[([^\]]*)\]/)?.[1] ?? "").split(",").map(Number);
check("the cap is 100", cap === 100, cap);
check("every page-size choice is within the cap", choices.length > 0 && choices.every(c => c > 0 && c <= cap), choices);
check("the form offers the choices with the cap applied", /name="pageSize"/.test(view) && /AuditLogQuery\.PageSizeChoices/.test(view));
check("the search box matches the server's limit", /maxlength="@AuditLogQuery\.MaxSearchLength"/.test(view));

console.log(failures === 0 ? "all passed" : `${failures} failed`);
process.exit(failures === 0 ? 0 : 1);
