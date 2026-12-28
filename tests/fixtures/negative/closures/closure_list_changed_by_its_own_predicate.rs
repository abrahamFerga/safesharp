fn main() {
    let mut list = vec![1, 2, 3];
    list.retain(|x| {
        list.push(*x);
        true
    });
}
