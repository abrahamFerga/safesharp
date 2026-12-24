#![allow(unused, non_snake_case)]
struct Name { Length: i32 }
trait INamed { fn Get(&self) -> Box<Name>; }
struct Person { name: Box<Name> }
impl INamed for Person { fn Get(&self) -> Box<Name> { self.name } }
fn main() {}
