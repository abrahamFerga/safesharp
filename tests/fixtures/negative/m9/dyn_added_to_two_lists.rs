#![allow(unused)]
trait Shape { fn area(&self) -> i32; fn grow(&mut self, by: i32); }
struct Square { a: i32 }
impl Shape for Square { fn area(&self) -> i32 { self.a * self.a } fn grow(&mut self, by: i32) { self.a += by; } }
struct Rect { w: i32 }
impl Shape for Rect { fn area(&self) -> i32 { self.w } fn grow(&mut self, by: i32) { self.w += by; } }
fn take(s: Box<dyn Shape>) {}
fn main() {}
fn f() { let mut a: Vec<Box<dyn Shape>> = Vec::new(); let mut b: Vec<Box<dyn Shape>> = Vec::new(); let square = Box::new(Square { a: 2 }); a.push(square); b.push(square); }
